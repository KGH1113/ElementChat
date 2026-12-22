using System;
using ElementChat.Chat;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.LiveChat;

namespace ElementChat.Session;

// The connection whose rows are shown and the one being opened next to it, and the handover between
// them. Game thread.
internal sealed class ChatConnections
{
  private readonly Func<IYouTubeApi> _create;
  private readonly ChatSnapshot _snapshot;
  private ChatConnection _current;
  private ChatConnection _opening;

  public bool HasCurrent => _current != null;
  public string Video => _current?.Video ?? "";
  public ConnectionState State => _current.State;
  public bool PushReady => _current?.PushReady == true;
  public int Wakeups => _current?.Wakeups ?? 0;

  // Null while nothing is being opened.
  public string OpeningVideo => _opening?.Video;
  public ConnectionState? OpeningState => _opening?.State;
  public int OpeningRetryAfterMs => _opening?.RetryAfterMs ?? 0;

  public ChatConnections(Func<IYouTubeApi> create, ChatSnapshot snapshot)
  {
    _create = create;
    _snapshot = snapshot;
  }

  public static bool Stopped(ConnectionState state) =>
    state is not (ConnectionState.Live or ConnectionState.Connecting or ConnectionState.Retrying);

  public void Open(string video) => Open(video, _create);

  public void Open(string video, Func<IYouTubeApi> create) => _current = new ChatConnection(video, create);

  public ChatLine[] Take() => _current.Take();

  // Null closes whatever is being opened.
  public void OpenNext(string video)
  {
    if (OpeningVideo == video)
      return;
    _opening?.Stop();
    _opening = video == null ? null : new ChatConnection(video, _create);
  }

  // It stopped by itself, so there is nothing left to cancel.
  public void DropNext() => _opening = null;

  // One mailbox becomes authoritative. A late response stays in its old
  // mailbox, and a successful handover records one change, not a blank frame.
  public ConnectionState HandOver()
  {
    _current?.Stop();
    _current = _opening;
    _opening = null;
    var state = _current.State;
    var next = state == ConnectionState.Live ? _current.Take() : null;
    if (next != null)
      _snapshot.Publish(next);
    else
      _snapshot.Clear();
    return state;
  }

  // Why the current connection stopped, and how long the service asked to wait.
  public (ConnectionState Reason, int RetryAfterMs) Failure(ConnectionState state)
  {
    int pause = _current.RetryAfterMs;
    // The two workers can both complete between Unity updates. Handle a
    // service-wide pause before detaching either terminal mailbox.
    if (_opening != null && ChannelFollower.Shared(_opening.State))
    {
      pause = Math.Max(pause, _opening.RetryAfterMs);
      if (state != ConnectionState.RateLimited)
        state = _opening.State;
    }
    return (state, pause);
  }

  public void Close()
  {
    _opening?.Stop();
    _opening = null;
    _current?.Stop();
    _current = null;
    _snapshot.Clear();
  }
}
