using System;
using System.Linq;
using ElementChat.Chat;
using ElementChat.Overlay.Feed;
using ElementChat.Overlay.Look;
using ElementChat.Session;
using ElementChat.Tests.Support;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Overlay;

internal static class FeedTests
{
  public static void Run()
  {
    foreach (bool korean in new[] { true, false })
    {
      ChatLine[] examples = ChatSamples.For(korean);
      ChatLine[] cards = ChatSamples.Specimen(korean);
      Check(examples.Length == 10 && cards.Length == 3, "Full and compact examples");
      Check(examples == ChatSamples.For(korean) && cards == ChatSamples.Specimen(korean), "Reuse examples");
      Check(examples.Any(line => line.Text.StartsWith("Lorem ipsum", StringComparison.Ordinal)), "Wrapping example");
      Check(examples[^2].Role == ChatLine.Paid && examples[^2].Amount.Length > 0, "Paid example");
      Check(cards[1].Role == ChatLine.Paid && cards[1].Amount.Length > 0, "Compact paid example");
    }

    var editor = new SamplePlayback();
    using var session = TestSessions.Create();
    CurrentChat.Session = session;
    session.Tick(100);
    editor.Toggle(true);
    Check(editor.Read().Single().Name == ChatSamples.For(true)[0].Name, "Start at the first sample");
    Check(new SamplePlayback().Read() == null, "Each preview has a separate sample");
    session.Tick(1250);
    Check(editor.Read().Length == 2, "The next sample arrives");
    Check(session.Display.Length == 0, "Sample never reaches live or replay");
    session.Tick(12000);
    Check(editor.Read() == null, "Sample finishes automatically");
    editor.Toggle(false);
    editor.Toggle(false);
    Check(editor.Read() == null, "Stop the sample at any time");

    CurrentChat.Session = IdleChatSession.Instance;

    var feed = new ChatFeed();
    var first = new ChatLine { Name = "A", ArrivedMs = 1 };
    var second = new ChatLine { Name = "B", ArrivedMs = 101 };
    var third = new ChatLine
    {
      Name = "C",
      ArrivedMs = 201,
      Role = ChatLine.Paid,
      Amount = "$2",
    };
    var rows = new[] { first, second };
    var initial = feed.Read(rows, 105, 2, 0);
    Check(initial.Count == 2 && initial.Rows[^2].Top && !initial.Rows[^1].Top, "first row spacing");
    var retained = initial.Rows[^1];
    var changed = feed.Read(new[] { first, second, third }, 220, 2, 0);
    Check(
      changed.Count == 2
        && changed.Rows[^2].Key == retained.Key
        && !changed.Equals(initial)
        && changed.Rows[^1].Amount == "$2",
      "Retained rows keep their view identity"
    );
    Check(changed.Rows.Select(r => r.Key).Distinct().Count() == ChatLine.Capacity, "keys remain unique");
    Check(feed.Read(rows, 250, 10, 200).Count == 1, "only newer row visible");
    Check(feed.NextExpiry == 301, "next expiry boundary");
    Check(feed.Read(rows, 301, 10, 200).Count == 0, "expired exactly on boundary");
    Check(feed.NextExpiry == long.MaxValue, "no pending expiry");
    Check(feed.Read(rows, 200, 10, 200).Count == 2, "replay clock reset");
    Check(feed.Read(rows, 210, 1, 0).Rows[^1].Name == "B", "show newest");
    Check(feed.Read(Array.Empty<ChatLine>(), 210, 2, 0).Count == 0, "clear on disconnect");

    var full = Enumerable.Range(0, 10).Select(n => new ChatLine { Text = n.ToString(), ArrivedMs = n * 100 }).ToArray();
    var start = feed.Read(full, 1000, 6, 30000);
    long before = GC.GetAllocatedBytesForCurrentThread();
    for (int frame = 0; frame < 250000; frame++)
      if (!start.Equals(feed.Read(full, 1000 + frame / 240, 6, 30000)))
        throw new Exception("Unexpected redraw during steady play");
    Check(GC.GetAllocatedBytesForCurrentThread() == before, "Idle overlay polling must not allocate");
    var replacement = full.Skip(1).Append(new ChatLine { Text = "new", ArrivedMs = 1050 }).ToArray();
    var cycle = new[] { replacement, full };
    var last = start;
    before = GC.GetAllocatedBytesForCurrentThread();
    for (int update = 0; update < 10000; update++)
    {
      var now = feed.Read(cycle[update % 2], 1800, 6, 30000);
      if (now.Equals(last) || !ReferenceEquals(now.Rows, start.Rows) || now.Rows[^1].Line != cycle[update % 2][^1])
        throw new Exception("Stale or replaced row buffer");
      last = now;
    }
    Check(GC.GetAllocatedBytesForCurrentThread() == before, "Incoming messages must reuse row storage");
    Check(ChatRowStyle.Opacity(true, 10, 240, 240, 20) < ChatRowStyle.Opacity(true, 60, 240, 240, 20), "Fainter near the top");
    Check(
      ChatRowStyle.Opacity(true, 200, 240, 240, 20) == 1
        && ChatRowStyle.Opacity(true, 10, 100, 240, 20) == 1
        && ChatRowStyle.Opacity(false, 10, 240, 240, 20) == 1,
      "Clear below, while there is room, and with it off"
    );
    Check(ChatMeasures.MostRows(240, 20) == 11 && ChatMeasures.MostRows(2400, 8) == ChatLine.Capacity, "As many as may fit");
    Check(feed.Read(full, 31000, 6, 30000).Count == 0, "All six timed out");
    Console.WriteLine(
      "PASS  Overlay expiry, reverse clock and allocation-free feed for 250,000 steady and 10,000 changing windows"
    );
  }
}
