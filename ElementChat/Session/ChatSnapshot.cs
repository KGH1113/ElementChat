using System;
using ElementChat.Chat;

namespace ElementChat.Session;

// The rows and the clock the element reads: live ones, or a replay's while one plays. Live rows are
// published here, and this is where a recorded run gets them. Game thread.
internal sealed class ChatSnapshot : IDisposable
{
  private IChatReplay _replay;
  private ChatLine[] _live = Array.Empty<ChatLine>();

  public long LiveMs { get; private set; }
  public bool HasLiveRows => _live.Length != 0;
  public bool ReplayAvailable => _replay?.Available == true;
  public bool Playing => _replay?.Playing == true;
  public bool LimitReached => _replay?.LimitReached == true;
  public bool Record => _replay?.Record == true;
  public ChatLine[] Display => Playing ? _replay.Display : _live;
  public long NowMs => Playing ? _replay.NowMs : LiveMs;

  public ChatSnapshot(IChatReplay replay, bool record)
  {
    _replay = replay;
    _replay.Record = record;
  }

  // False when there is nothing to change.
  public bool ChangeRecord(bool record)
  {
    if (_replay == null || _replay.Record == record)
      return false;
    _replay.Record = record;
    return true;
  }

  public void Advance(long nowMs)
  {
    LiveMs = nowMs;
    _replay?.Tick(nowMs);
  }

  public void Publish(ChatLine[] next)
  {
    // Only the game thread stamps a row, once, immediately before its first display.
    foreach (var line in next)
      if (line.ArrivedMs == 0)
        line.ArrivedMs = LiveMs;
    _live = next;
    _replay?.Publish(next, LiveMs);
  }

  // Publishes nothing when there is nothing to take away.
  public void Clear()
  {
    if (HasLiveRows)
      Publish(Array.Empty<ChatLine>());
  }

  public void Expire() => _replay?.Expire();

  public void Dispose()
  {
    _replay?.Dispose();
    _replay = null;
  }
}
