using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using ElementChat.Chat;
using ElementChat.Overlay.Feed;
using ElementChat.Replay;
using ElementChat.Tests.Support;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Replay;

// Exercise the installed binary in a separate test process, with its in-memory
// capture/playback engine. No game launch, database, settings or replay file writes.
internal static class InstalledReplayTests
{
  public static void Run()
  {
    string mods = Environment.GetEnvironmentVariable("ADOFAI_MODS_DIR");
    string managed = Environment.GetEnvironmentVariable("ADOFAI_MANAGED");
    string root = Path.Combine(mods, "TUFReplay");
    var info = Path.Combine(root, "Info.json");
    if (!File.Exists(info))
    {
      Console.WriteLine("SKIP  TUFReplay is not installed");
      return;
    }
    string version = JsonDocument.Parse(File.ReadAllText(info)).RootElement.GetProperty("Version").GetString();
    string folder = Path.Combine(root, "Runtime", "versions", version);
    var dll = Path.Combine(folder, "TUFReplay.dll");
    if (!File.Exists(dll))
    {
      Console.WriteLine("SKIP  No versioned TUFReplay runtime");
      return;
    }
    AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
    {
      string file = new AssemblyName(args.Name).Name + ".dll";
      foreach (var dir in new[] { folder, managed })
        if (File.Exists(Path.Combine(dir, file)))
          return Assembly.LoadFrom(Path.Combine(dir, file));
      return null;
    };

    using var chat = new ChatReplay(Console.WriteLine);
    chat.Tick(0);
    Assembly assembly = Assembly.LoadFrom(dll);
    Type Api(string name) => assembly.GetType("TUFReplay.ModApi." + name, true);
    var log = new List<string>();
    ReplayFixture.SetLog(assembly, log.Add);
    var capture = Api("Recording.RunStateCapture");
    var sessions = Api("Playback.ReplaySessions");
    chat.Tick(3000);
    Check(chat.Available, "ReplayApi registration failed: " + string.Join(" | ", log));
    long timeUs = 0;

    object Start() => capture.GetMethod("Begin").Invoke(null, new object[] { "test", (Func<long>)(() => timeUs) });
    object End(object run) => capture.GetMethod("Close").Invoke(run, null);
    var a = new ChatLine
    {
      Name = "가",
      Text = "first",
      ArrivedMs = 3000,
    };
    var b = new ChatLine
    {
      Name = "나",
      Text = "second",
      ArrivedMs = 3500,
      Amount = "₩1,000",
      Role = ChatLine.Paid,
    };
    var hidden = new ChatLine
    {
      Name = "hidden",
      Text = "private",
      ArrivedMs = 5000,
    };
    var c = new ChatLine
    {
      Name = "다",
      Text = "third",
      ArrivedMs = 6100,
    };
    chat.Publish(new[] { a }, 3000);
    var run = Start();
    timeUs = 500000;
    chat.Publish(new[] { a, b }, 3500);
    chat.Publish(new[] { a, b }, 3501); // Identical rows must not consume another event.
    timeUs = 1200000;
    chat.Publish(new[] { b }, 4200);
    timeUs = 1500000;
    chat.Record = false;
    chat.Publish(new[] { b, hidden }, 5000);
    chat.Record = true;
    timeUs = 3100000;
    chat.Publish(new[] { b, hidden, c }, 6100);
    timeUs = 8100000;
    chat.Tick(11100);
    chat.Expire();
    chat.Expire();
    var captured = End(run);
    Check(!chat.LimitReached, "Rejected delta: " + string.Join(" | ", log));

    object stored = ReplayFixture.Stored(assembly, captured, 1, 5);
    foreach (bool render in new[] { false, true })
    {
      object video = render
        ? Activator.CreateInstance(Api("Playback.ReplayRender"), 1920, 1080, 60, false, null)
        : null;
      var playing = sessions.GetMethod("Begin").Invoke(null, new[] { "test", video, stored });
      void Advance(long us, bool seek = false) =>
        sessions
          .GetMethod(seek ? "SeekEvents" : "AdvanceEvents", new[] { typeof(long), typeof(long) })
          .Invoke(null, new object[] { us, us * 10 });
      string Lines() => string.Join(",", chat.Display.Select(x => x.Text));
      Check(chat.Playing && Lines() == "first", "Snapshot not restored: " + string.Join(" | ", log));
      Advance(499999);
      Check(Lines() == "first", "event arrived early");
      Advance(500000);
      Check(Lines() == "first,second" && chat.Display[1].Amount == "₩1,000", "addition");
      Advance(1200000);
      Check(Lines() == "second", "moderation");
      Advance(1500000);
      Check(Lines() == "", "recording disabled");
      Advance(3100000);
      Check(Lines() == "third", "recording resumed");
      var feed = new ChatFeed();
      Advance(8000000, true);
      Check(feed.Read(chat.Display, chat.NowMs, 6, 5000).Count == 1, "Visible before expiry on seek");
      Advance(9000000, true);
      Check(feed.Read(chat.Display, chat.NowMs, 6, 5000).Count == 0, "Hidden after expiry on seek");
      Check(feed.Read(chat.Display, chat.NowMs, 6, 0).Count == 1, "Untimed layout ignores expiry");
      Advance(800000, true);
      Check(Lines() == "first,second", "backward seek");
      Advance(1300000, true);
      Check(Lines() == "second", "forward seek");
      playing.GetType().GetMethod("End").Invoke(playing, null);
      Check(!chat.Playing && chat.Display.Length == 0, "end");
    }

    // A seek target and the provider's monotonically increasing session clock
    // are independent. TUFReplay passes that one clock to all rebuilt events.
    // Verify the visible result on both sides of an expiry, including a row
    // which already existed before this run and a row added during the run.
    object Playback(object record) => sessions.GetMethod("Begin").Invoke(null, new[] { "timing", null, record });
    void At(int songMs, int clockMs, bool seek = false)
    {
      long ticks = clockMs * TimeSpan.TicksPerMillisecond;
      sessions.GetMethod("Clock", new[] { typeof(long) }).Invoke(null, new object[] { ticks });
      sessions
        .GetMethod(seek ? "SeekEvents" : "AdvanceEvents", new[] { typeof(long), typeof(long) })
        .Invoke(null, new object[] { songMs * 1000L, ticks });
    }

    const long origin = 13000;
    var pre = new ChatLine { Text = "before", ArrivedMs = origin - 1000 };
    var mid = new ChatLine { Text = "during", ArrivedMs = origin + 3000 };
    timeUs = 0;
    chat.Publish(new[] { pre }, origin);
    run = Start();
    timeUs = 3000000;
    chat.Publish(new[] { pre, mid }, origin + 3000);
    foreach (int time in new[] { 9000, 13000 })
    {
      timeUs = time * 1000L;
      chat.Tick(origin + time);
      chat.Expire();
    }
    var recorded = ReplayFixture.Stored(assembly, End(run), 1, 3);
    var session = Playback(recorded);
    var visible = new ChatFeed();
    int Visible() => visible.Read(chat.Display, chat.NowMs, 6, 10000).Count;
    At(8999, 50000, true);
    Check(Visible() == 2, "Both rows visible just before first expiry after a seek");
    chat.Publish(new[] { hidden }, origin + 40000);
    Check(Visible() == 2 && chat.Display[0].Text == "before", "Live updates independent of a seek");
    At(9000, 50001);
    Check(Visible() == 1 && chat.Display[1].Text == "during", "Snapshot expires at the recorded marker");
    At(12999, 60000, true);
    Check(Visible() == 1, "Delta still visible immediately before second expiry");
    At(13000, 60001);
    Check(Visible() == 0, "Delta expires after seek regardless of the session clock");
    At(500, 70000, true);
    Check(Visible() == 1 && chat.Display[0].Text == "before", "Rewind restores the pre-run row");
    At(13000, 75000, true);
    Check(Visible() == 0, "Forward seek re-applies all expiry markers");
    session.GetType().GetMethod("End").Invoke(session, null);
    Check(!chat.Playing && chat.Display.Length == 0, "No replay rows survive the replay");

    // A channel can first go live after the level has started. Recording
    // can also be enabled in the middle of that run. Neither case should
    // require a non-null starting snapshot or disclose an excluded row.
    timeUs = 0;
    chat.Record = false;
    run = Start();
    chat.Publish(new[] { hidden }, origin + 50000);
    chat.Record = true;
    timeUs = 1000000;
    chat.Publish(new[] { hidden, mid }, origin + 51000);
    timeUs = 2000000;
    chat.Publish(Array.Empty<ChatLine>(), origin + 52000);
    session = Playback(ReplayFixture.Stored(assembly, End(run), 0, 2));
    Check(chat.Playing && chat.Display.Length == 0, "An opted-out start has no snapshot");
    At(1500, 24000, true);
    Check(chat.Display.Length == 1 && chat.Display[0].Text == "during", "Mid-run opt-in includes only later messages");
    At(2100, 26000, true);
    Check(chat.Display.Length == 0, "Restart clears the old chat on the replay");
    session.GetType().GetMethod("End").Invoke(session, null);

    var pages = Enumerable
      .Range(0, 200)
      .Select(i =>
        new[]
        {
          new ChatLine
          {
            Name = "Lumi",
            Text = "다음 곡도 기대할게요 " + i,
            ArrivedMs = i * 2000L,
          },
        }
      )
      .ToArray();
    run = Start();
    long started = Stopwatch.GetTimestamp();
    long before = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < pages.Length; i++)
    {
      timeUs = i * 2000000L;
      chat.Publish(pages[i], timeUs / 1000);
    }
    long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
    double micros = (Stopwatch.GetTimestamp() - started) * (1e6 / Stopwatch.Frequency / pages.Length);
    Console.WriteLine(
      $"ReplayApi event serialization, 1 new message: {allocated / pages.Length} B/event, {micros:F2} us/event"
    );
    End(run);

    // Each update replaces every row. Verify early, late and out-of-order
    // seeks across a real serialized run, including all displayed fields.
    var bursts = Enumerable
      .Range(0, 200)
      .Select(i =>
        Enumerable
          .Range(0, ChatLine.Capacity)
          .Select(row => new ChatLine
          {
            Name = $"Viewer {row}",
            Text = $"화면 {i} 메시지 {row}",
            Amount = row == 3 ? "₩5,000" : "",
            Role = row == 3 ? ChatLine.Paid : ChatLine.Viewer,
            ArrivedMs = (i + 1) * 500L,
          })
          .ToArray()
      )
      .ToArray();
    timeUs = 0;
    chat.Publish(Array.Empty<ChatLine>(), 0);
    run = Start();
    started = Stopwatch.GetTimestamp();
    before = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < bursts.Length; i++)
    {
      timeUs = (i + 1) * 500000L;
      chat.Publish(bursts[i], timeUs / 1000);
    }
    allocated = GC.GetAllocatedBytesForCurrentThread() - before;
    micros = (Stopwatch.GetTimestamp() - started) * (1e6 / Stopwatch.Frequency / bursts.Length);
    Console.WriteLine(
      $"ReplayApi event serialization, {ChatLine.Capacity} new messages: {allocated / bursts.Length} B/event, {micros:F2} us/event"
    );
    var burstRun = End(run);
    Check(!chat.LimitReached, "Replay stored a full burst sequence");
    session = Playback(ReplayFixture.Stored(assembly, burstRun, 0, bursts.Length));
    int clockMs = 110000;
    foreach (int page in new[] { 0, 1, 199, 54, 188, 0 })
    {
      At((page + 1) * 500, clockMs += 1000, true);
      Check(chat.Display.Length == ChatLine.Capacity, "Replay keeps a bounded complete window");
      for (int row = 0; row < chat.Display.Length; row++)
      {
        var actual = chat.Display[row];
        var expected = bursts[page][row];
        Check(
          actual.Text == expected.Text
            && actual.Name == expected.Name
            && actual.Role == expected.Role
            && actual.Amount == expected.Amount,
          "A later update cannot mutate earlier event content"
        );
      }
    }
    session.GetType().GetMethod("End").Invoke(session, null);
    timeUs = 0;
    run = Start();
    for (int i = 0; i < 1001; i++)
      chat.Publish(
        new[]
        {
          new ChatLine { Text = "x", ArrivedMs = i },
        },
        i
      );
    End(run);
    Check(chat.LimitReached, "TUFReplay event budget");
    End(Start());
    Check(!chat.LimitReached, "new run resets budget");
    chat.Dispose();
    var api = assembly.GetType("TUFReplay.ReplayApi");
    Check(!(bool)api.GetMethod("IsRegistered").Invoke(null, new object[] { "ElementChat" }), "provider cleanup");
    Console.WriteLine(
      $"PASS  Installed TUFReplay {version}: registration, timed capture, replay, render, seeks, privacy, limit, unload"
    );
  }
}
