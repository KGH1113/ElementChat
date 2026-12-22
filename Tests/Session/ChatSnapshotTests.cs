using System;
using ElementChat.Chat;
using ElementChat.Session;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Session;

internal static class ChatSnapshotTests
{
  private sealed class Replay : IChatReplay
  {
    public bool Available => true;
    public bool Playing { get; set; }
    public bool LimitReached => false;
    public bool Record { get; set; }
    public ChatLine[] Display { get; } = { new ChatLine { Text = "replayed" } };
    public long NowMs => 42;
    public int Published;
    public bool Disposed;

    public void Tick(long liveMs) { }

    public void Publish(ChatLine[] lines, long liveMs) => Published++;

    public void Expire() { }

    public void Dispose() => Disposed = true;
  }

  public static void Run()
  {
    var replay = new Replay();
    var snapshot = new ChatSnapshot(replay, true);
    Check(snapshot.Record && !snapshot.ChangeRecord(true) && snapshot.ChangeRecord(false), "Report changes only");

    snapshot.Advance(100);
    snapshot.Clear();
    Check(replay.Published == 0, "Clearing no rows is not a change");
    var rows = new[] { new ChatLine { Text = "live" } };
    snapshot.Publish(rows);
    snapshot.Advance(200);
    snapshot.Publish(rows);
    Check(rows[0].ArrivedMs == 100 && replay.Published == 2, "Stamp a row once");

    replay.Playing = true;
    Check(snapshot.Display == replay.Display && snapshot.NowMs == 42, "A replay takes over rows and clock");
    replay.Playing = false;
    Check(snapshot.Display == rows && snapshot.NowMs == 200, "Back to the live rows");
    snapshot.Clear();
    Check(!snapshot.HasLiveRows && replay.Published == 3, "Clear the rows");

    snapshot.Dispose();
    Check(replay.Disposed && !snapshot.ReplayAvailable && !snapshot.ChangeRecord(true), "Release the replay");
  }
}
