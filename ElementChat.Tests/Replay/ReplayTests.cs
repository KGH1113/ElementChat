using System;
using ElementChat.Chat;
using ElementChat.Replay;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Replay;

internal static class ReplayTests
{
  public static void Run()
  {
    ReplayRecorderTests.Execute();
    ReplayPlayerTests.Run();

    using (var replay = new ChatReplay(null))
    {
      var provider = replay.Provider;
      var live = new ChatLine
      {
        Name = "Live",
        Text = "first",
        ArrivedMs = 850,
      };
      replay.Publish(new[] { live }, 1000);
      var snapshot = provider.CaptureRunState();
      Check(snapshot != null && snapshot.Lines.Length == 1, "Snapshot should contain the live page");
      Check(
        snapshot.Lines[0].Name == "Live" && snapshot.Lines[0].AgeMs == 150,
        "Snapshot should preserve text and relative age"
      );
      replay.Record = false;
      Check(provider.CaptureRunState() == null, "Disabled recording must not capture chat");
      replay.Record = true;

      provider.OnReplayBegin(false);
      Check(
        replay.Playing && replay.Display.Length == 0 && replay.NowMs == 0,
        "Replay should begin with an empty page"
      );
      provider.OnReplayState(null, 0);
      Check(replay.Display.Length == 0, "A missing state must clear the page");
      provider.OnReplayState(snapshot, 0);
      Check(replay.Display.Length == 1 && replay.Display[0].ArrivedMs == -150, "Initial age must use replay time");
      replay.Publish(
        new[]
        {
          new ChatLine { Name = "New live", Text = "private" },
        },
        1100
      );
      Check(replay.Display.Length == 1 && replay.Display[0].Name == "Live", "Live updates must not bleed into replay");

      var hostile = new ReplayLine
      {
        Name = new string('n', 80) + "\u0001",
        Text = new string('x', 300) + "\u0002",
        Amount = new string('a', 50),
        Role = 999,
        AgeMs = 20,
      };
      var delta = new ReplayDelta { Retained = new[] { 0 }, Added = new[] { hostile } };
      provider.OnReplayEvent(delta, 500 * TimeSpan.TicksPerMillisecond);
      Check(replay.Display.Length == 2 && replay.Display[0].Name == "Live", "Delta should retain the previous row");
      var added = replay.Display[1];
      Check(
        added.Name == ChatText.Clean(hostile.Name, 40) && added.Name.Length <= 40,
        "Name must be sanitized and bounded"
      );
      Check(
        added.Text == ChatText.Clean(hostile.Text, 240) && added.Text.Length <= 240,
        "Text must be sanitized and bounded"
      );
      Check(
        added.Amount == ChatText.Clean(hostile.Amount, 24) && added.Amount.Length <= 24,
        "Amount must be sanitized and bounded"
      );
      Check(added.Role == ChatLine.Paid && added.ArrivedMs == 480, "Role and arrival time must be bounded");
      provider.OnReplayClock(900 * TimeSpan.TicksPerMillisecond);
      Check(replay.NowMs == 900, "Replay clock must use milliseconds");

      provider.OnReplayState(snapshot, 700 * TimeSpan.TicksPerMillisecond);
      Check(
        replay.Display.Length == 1 && replay.Display[0].ArrivedMs == 550,
        "Seek must reset to the initial snapshot"
      );
      provider.OnReplayEvent(delta, 700 * TimeSpan.TicksPerMillisecond);
      Check(
        replay.Display.Length == 2 && replay.Display[1].ArrivedMs == 680,
        "Seek must rebuild deltas at callback time"
      );
      provider.OnReplayEvent(new ReplayDelta { Retained = Array.Empty<int>(), Added = Array.Empty<ReplayLine>() }, 0);
      Check(replay.Display.Length == 0, "An empty delta must clear the page");

      var many = new ReplayLine[ChatLine.Capacity + 2];
      for (int i = 0; i < many.Length; i++)
        many[i] = new ReplayLine { Name = "row", Role = -10 };
      provider.OnReplayState(new ReplayPage { Lines = many }, 0);
      Check(
        replay.Display.Length == ChatLine.Capacity && replay.Display[0].Role == ChatLine.Viewer,
        "Untrusted pages and roles must be bounded"
      );
      provider.OnReplayEnd();
      Check(!replay.Playing && replay.Display.Length == 0 && replay.NowMs == 0, "Replay end must clear replay state");
      provider.OnReplayBegin(true);
      provider.OnReplayState(null, 0);
      Check(replay.Playing && replay.Display.Length == 0, "Offline render must handle missing state");

      // Warm up the clock callback before measuring the per-frame path.
      for (int i = 0; i < 1000; i++)
        provider.OnReplayClock(i);
      long before = GC.GetAllocatedBytesForCurrentThread();
      for (int i = 0; i < 10000; i++)
        provider.OnReplayClock(i);
      long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
      Check(allocated == 0, "Replay clock must not allocate per frame");
    }
  }
}
