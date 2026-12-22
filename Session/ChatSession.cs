using System;
using System.Diagnostics;
using ElementChat.Chat;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.LiveChat;

namespace ElementChat.Session;

// Game thread. A session is shared across profiles, copies of the element and editor previews.
// Only a user-selected channel can reconnect. A direct video is never persisted.
internal sealed class ChatSession : IChatSession, IDisposable
{
  private readonly IChatPreferences _preferences;
  private readonly Func<string, IChannelDirectory> _directory;
  private readonly RememberedChannel _remembered;
  private readonly ChatSnapshot _snapshot;
  private readonly ChatConnections _connections;
  private readonly PlacementPause _pause;
  private FollowedChannel _channel;
  private bool _disposed;

  public string Source { get; private set; } = "";
  public bool IsChannel => _channel != null;
  public string Video => _connections.Video;
  internal bool PushReady => _connections.PushReady;
  internal int Wakeups => _connections.Wakeups;
  public bool Active => _connections.HasCurrent || IsChannel;
  public ConnectionState Status { get; private set; }
  public bool ReplayAvailable => _snapshot.ReplayAvailable;
  public bool Playing => _snapshot.Playing;
  public bool LimitReached => _snapshot.LimitReached;
  public bool Record
  {
    get => _snapshot.Record;
    set
    {
      if (_snapshot.ChangeRecord(value))
        _preferences.SaveChatInReplays = value;
    }
  }

  public ChatLine[] Display
  {
    get
    {
      _pause.Viewed(_snapshot.LiveMs);
      return _snapshot.Display;
    }
  }
  public long NowMs => _snapshot.NowMs;
  public int RetrySeconds => _channel?.RetrySeconds(_snapshot.LiveMs) ?? 0;
  public bool CanRetry => _channel?.CanRefresh(_snapshot.LiveMs) == true;

  public ChatSession(
    IChatPreferences preferences,
    IChatReplay replay,
    Func<bool> hasPlacedOverlay,
    Func<string, IChannelDirectory> directory,
    Func<IYouTubeApi> chat
  )
  {
    _preferences = preferences;
    _directory = directory;
    _remembered = new RememberedChannel(preferences);
    _snapshot = new ChatSnapshot(replay, preferences.SaveChatInReplays);
    _connections = new ChatConnections(chat, _snapshot);
    _pause = new PlacementPause(hasPlacedOverlay);
    Tick();
  }

  // The channel stays saved for the next session.
  public void Dispose()
  {
    Suspend();
    _disposed = true;
    Source = "";
    _snapshot.Dispose();
  }

  public bool Connect(string input)
  {
    if (_disposed || Active || Playing)
      return false;
    string video = YouTubeInput.VideoId(input);
    if (video != null)
    {
      Begin(video);
      return true;
    }
    string channel = YouTubeInput.Channel(input);
    if (channel == null)
      return false;
    Disconnect();
    _remembered.Remember(channel);
    Follow();
    return true;
  }

  public void Disconnect()
  {
    Suspend();
    _remembered.Forget();
  }

  public void Retry() => _channel?.Refresh(_snapshot.LiveMs);

  public void Expire() => _snapshot.Expire();

  // Shows rows as if a connection had delivered them.
  internal void Publish(ChatLine[] lines) => _snapshot.Publish(lines);

  // A test or preview can give the single video its own transport.
  internal void Begin(string video, Func<IYouTubeApi> create = null)
  {
    Disconnect();
    Source = video;
    _pause.Viewed(_snapshot.LiveMs);
    Status = ConnectionState.Connecting;
    if (create == null)
      _connections.Open(video);
    else
      _connections.Open(video, create);
  }

  internal void PlacementChanged(bool placed)
  {
    if (!placed)
    {
      // Kit.Watch reports applied changes. A thumbnail or open editor may
      // keep reading Display long after the last real placement was removed.
      Suspend();
      return;
    }
    _pause.ResumeWhenPossible(!_disposed && !Active && _remembered.Exists);
  }

  public void Tick() => Tick((long)(Stopwatch.GetTimestamp() * (1000.0 / Stopwatch.Frequency)));

  // The order of these steps matters.
  public void Tick(long nowMs)
  {
    _snapshot.Advance(nowMs);
    if (_pause.ShouldResume(Playing))
      Follow();
    if ((Active || _snapshot.HasLiveRows) && _pause.Abandoned(nowMs))
      Suspend();
    if (_channel != null && _connections.HasCurrent)
    {
      // Observe a terminal chat response before a simultaneous discovery
      // could start another connection (especially after a rate limit).
      var state = _connections.State;
      if (FinishIfStopped(state, nowMs))
        return;
      _channel.Observe(state, Status, nowMs);
    }
    _channel?.Advance(nowMs);
    Deliver(nowMs);
  }

  private void Follow()
  {
    _pause.ResumeWhenPossible(false);
    Source = _remembered.Source;
    _pause.Viewed(_snapshot.LiveMs);
    Status = ConnectionState.Connecting;
    _channel = new FollowedChannel(_directory, _remembered, _connections, _snapshot.LiveMs);
  }

  private void Suspend()
  {
    _pause.ResumeWhenPossible(false);
    _channel?.Dispose();
    _channel = null;
    _connections.Close();
    Status = ConnectionState.Idle;
  }

  private void Deliver(long nowMs)
  {
    if (!_connections.HasCurrent)
    {
      if (_channel != null)
        Status = _channel.State;
      return;
    }
    // Unconfirmed history can belong to an archived room still listed
    // during a restart. Leave it in the mailbox until the first live page.
    ChatLine[] next =
      _channel == null || _channel.HasJoined || _connections.State == ConnectionState.Live ? _connections.Take() : null;
    Status = _connections.State;
    // The worker may have finished while we were applying the directory.
    // Never hand its final, stale mailbox to a new run.
    if (!FinishIfStopped(Status, nowMs) && next != null)
      _snapshot.Publish(next);
  }

  private bool FinishIfStopped(ConnectionState state, long nowMs)
  {
    if (!ChatConnections.Stopped(state))
      return false;
    var (reason, retryAfterMs) = _connections.Failure(state);
    _channel?.Lost(nowMs, reason, retryAfterMs);
    if (_channel != null && _channel.Video == _connections.OpeningVideo)
    {
      Status = _connections.HandOver();
      return true;
    }
    _connections.Close();
    Status = _channel?.State ?? (reason == ConnectionState.Interrupted ? ConnectionState.Ended : reason);
    return true;
  }
}
