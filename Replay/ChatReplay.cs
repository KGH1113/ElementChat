using System;
using ElementChat.Chat;
using ElementChat.Session;

namespace ElementChat.Replay;

// Chat in TUFReplay's replays, as the session sees it. Holds together the connection to
// ReplayApi, the recorder, the player and the provider TUFReplay calls.
internal sealed class ChatReplay : IChatReplay
{
  private readonly ReplayConnection _connection;
  private readonly ReplayRecorder _recorder;
  private readonly ReplayPlayer _player = new();

  public ChatReplay(Action<string> log)
  {
    var warning = new ReplayWarning(log);
    _connection = new ReplayConnection(warning);
    _recorder = new ReplayRecorder(_connection, () => _player.Playing, warning);
    Provider = new ReplayProvider(_recorder, _player);
  }

  internal ReplayProvider Provider { get; }

  public bool Available => _connection.Available;
  public bool Playing => _player.Playing;
  public ChatLine[] Display => _player.Display;
  public long NowMs => _player.NowMs;
  public bool LimitReached => _recorder.LimitReached;

  public bool Record
  {
    get => _recorder.Enabled;
    set => _recorder.Enabled = value;
  }

  public void Tick(long liveMs)
  {
    _recorder.Advance(liveMs);
    _connection.Tick(liveMs, Provider);
  }

  public void Publish(ChatLine[] lines, long liveMs) => _recorder.Publish(lines, liveMs);

  public void Expire() => _recorder.Expire();

  public void Dispose()
  {
    _connection.Dispose();
    _player.End();
  }
}
