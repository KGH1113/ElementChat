using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ElementChat.Tests;

internal static class Program
{
  public static void Main()
  {
    Manifest();
    Inputs();
    ChannelInputTests.Run();
    DirectoryTests.Run().GetAwaiter().GetResult();
    YouTubeTests.Run();
    WebCancellationTests.Run().GetAwaiter().GetResult();
    ParserBenchmarks.Run();
    PushTests.Run().GetAwaiter().GetResult();

    PollerTests.Run();
    ReplayTests.Run();
    FeedTests.Run();
    PaletteTests.Run();
    Session();
    FollowTests.Run();
    LiveHandoverTests.Run();
    LiveSessionTests.Run();
    LiveLatencyTests.Run().GetAwaiter().GetResult();
    InstalledReplayTests.Run();
    Console.WriteLine(
      "PASS  Input, public web chat, polling, moderation, cancellation, replay callbacks and game thread"
    );
  }

  internal static void Check(bool passed, string what)
  {
    if (!passed)
      throw new InvalidOperationException(what);
  }

  private static void Manifest()
  {
    using var info = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Info.json")));
    string Read(string property) => info.RootElement.GetProperty(property).GetString();
    var assembly = typeof(ChatSession).Assembly;
    Check(
      assembly.GetName().Name + ".dll" == Read("AssemblyName")
        && assembly.GetName().Version.ToString(3) == Read("Version"),
      "assembly name/version mismatch"
    );
    Check(
      Read("EntryMethod") == typeof(ElementChat.Main).FullName + "." + nameof(ElementChat.Main.Load)
        && typeof(ElementChat.Main).GetMethod("Load")?.ReturnType == typeof(bool),
      "UMM entry"
    );
    var element = typeof(ChatElement).GetCustomAttribute<ElementKit.ElementAttribute>();
    Check(
      element != null
        && Read("Id") + "/" + element.Key == "ElementChat/youtube-chat"
        && element.BuiltWith == ElementKit.Kit.ApiVersion
        && element.Scales
        && !element.ScreenSurface,
      "ElementKit registration"
    );
    Check(
      Array.TrueForAll(
        typeof(ChatSettings).GetFields(),
        f => !f.Name.Contains("Key") && !f.Name.Contains("Video") && !f.Name.Contains("Token")
      ),
      "session leaks into settings"
    );
  }

  private static void Inputs()
  {
    const string id = "a_b-Cd12x3Z";
    foreach (
      string link in new[]
      {
        "  " + id,
        "https://youtu.be/" + id + "?si=z",
        "youtube.com/live/" + id,
        "www.youtube.com/watch?t=1&v=" + id,
        "https://m.youtube.com/shorts/" + id,
        "https://www.youtube.com/live_chat?v=" + id,
        "youtube.com/embed/" + id,
      }
    )
      Check(YouTubeInput.VideoId(link) == id, "valid video: " + link);
    foreach (
      string link in new[]
      {
        null,
        "",
        "hello",
        "https://youtube.com.invalid/watch?v=" + id,
        "file://" + id,
        "https://www.youtube.com@invalid.example/watch?v=" + id,
        "https://invalid@youtube.com/watch?v=" + id,
        "https://youtube.com/@example/live",
        "https://youtu.be/" + id + "/foo",
        "https://youtu.be/aaaaaaaaaa%",
      }
    )
      Check(YouTubeInput.VideoId(link) == null, "invalid video: " + link);
    Check(ChatText.Clean(" <size=900>\r\n안녕\u202e ", 40) == "‹size=900›  안녕", "TMP markup, controls and bidi");
    Check(ChatText.Clean("a\U0001F525b", 2) == "a" && ChatText.Clean("a\U0001F525b", 3).Length == 3, "split surrogate");
    Check(ChatText.Clean(null, 20) == "" && ChatText.Clean("\ud800x\udc00", 20) == "x", "malformed unicode");
  }

  private sealed class LiveApi : IYouTubeApi
  {
    public readonly ManualResetEventSlim Disposed = new();

    public Task<string> ResolveAsync(string videoId, CancellationToken cancel) => Task.FromResult("test");

    public Task<YouTubePage> ReadAsync(string chatId, string pageToken, CancellationToken cancel) =>
      Task.FromResult(
        new YouTubePage
        {
          NextToken = "more",
          Items = new[]
          {
            new YouTubeItem
            {
              Id = "1",
              Line = new ChatLine { Text = "hello" },
            },
          },
        }
      );

    public void Dispose() => Disposed.Set();
  }

  private static void Session()
  {
    var api = new LiveApi();
    bool placed = true;
    bool preference = true;
    ChatSession.Start(Console.WriteLine, rememberRecording: value => preference = value);
    ChatSession.Record = false;
    ChatSession.Stop();
    Check(!preference, "Remember opt-out");
    ChatSession.Start(Console.WriteLine, () => placed, preference, value => preference = value);
    try
    {
      Check(!ChatSession.Record, "Opt-out survives a new session");
      ChatSession.Record = true;
      Check(preference, "Remember re-enabling recording");
      Check(!ChatSession.Connect("invalid"), "reject before request");
      ChatSession.Begin("a_b-Cd12x3Z", () => api);
      Check(
        SpinWait.SpinUntil(
          () =>
          {
            ChatSession.Update();
            return ChatSession.Status == ConnectionState.Live && ChatSession.Display.Length == 1;
          },
          3000
        ),
        "receive on the game thread"
      );
      var live = ChatSession.Display;
      Check(live[0].Text == "hello" && live[0].ArrivedMs > 0, "stamp on delivery");
      for (int i = 0; i < 5000; i++)
        ChatSession.Update();
      const int count = 250000;
      long start = Stopwatch.GetTimestamp();
      long before = GC.GetAllocatedBytesForCurrentThread();
      for (int i = 0; i < count; i++)
      {
        ChatSession.Update();
        if (!ReferenceEquals(live, ChatSession.Display))
          throw new Exception("Changed without messages");
      }
      long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
      double ns = (Stopwatch.GetTimestamp() - start) * (1e9 / Stopwatch.Frequency / count);
      Console.WriteLine(
        $"Game-thread update + snapshot read ({RuntimeInformation.FrameworkDescription}, {count:N0} steady frames): {bytes} B total, {ns:F1} ns/frame"
      );
      Check(bytes == 0, "game-thread allocations");
      long now = ChatSession.NowMs;
      ChatSession.Update(now + 6000);
      Check(ChatSession.Active, "HUD hidden with an applied element must keep recording");
      placed = false;
      ChatSession.Update(now + 9000);
      Check(ChatSession.Active, "allow editor transition");
      ChatSession.Update(now + 12000);
      Check(ChatSession.Display.Length == 0 && !ChatSession.Active, "Remove last element, stop polling and clear");
      Check(api.Disposed.Wait(3000), "cancellation disposes transport");
    }
    finally
    {
      ChatSession.Stop();
    }
  }
}
