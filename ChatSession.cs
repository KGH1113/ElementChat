using System;
using System.Diagnostics;

namespace ElementChat;

// Game thread. A session is shared across profiles, copies of the element and editor previews.
// Only a user-selected channel can reconnect. A direct video is never persisted.
internal static class ChatSession
{
  private static ChatReplay _replay;
  private static ChatConnection _connection;
  private static ChatConnection _opening;
  private static ChatLine[] _live = Array.Empty<ChatLine>();
  private static long _liveMs,
    _lastViewMs;
  private static Func<bool> _hasPlacedOverlay;
  private static Action<bool> _rememberRecording;
  private static Action<string> _rememberChannel;
  private static Func<string, IChannelDirectory> _directory;
  private static Func<IYouTubeApi> _chat;
  private static ChannelFollower _follow;
  private static string _saved = "",
    _canonical = "";
  private static bool _resume;

  public static string Source { get; private set; } = "";
  public static bool IsChannel => _follow != null;

  public static string Video { get; private set; } = "";
  internal static bool PushReady => _connection?.PushReady == true;
  internal static int Wakeups => _connection?.Wakeups ?? 0;
  public static bool Active => _connection != null || IsChannel;
  public static ConnectionState Status { get; private set; }
  public static bool ReplayAvailable => _replay?.Available == true;
  public static bool Playing => _replay?.Playing == true;
  public static bool LimitReached => _replay?.LimitReached == true;
  public static bool Record
  {
    get => _replay?.Record == true;
    set
    {
      if (_replay == null || _replay.Record == value)
        return;
      _replay.Record = value;
      _rememberRecording?.Invoke(value);
    }
  }

  public static ChatLine[] Display
  {
    get
    {
      _lastViewMs = _liveMs;
      return Playing ? _replay.Display : _live;
    }
  }
  public static long NowMs => Playing ? _replay.NowMs : _liveMs;

  internal static void Expire() => _replay?.Expire();

  public static void Start(
    Action<string> log,
    Func<bool> hasPlacedOverlay = null,
    bool record = true,
    Action<bool> rememberRecording = null,
    string savedChannel = null,
    Action<string> rememberChannel = null,
    Func<string, IChannelDirectory> directory = null,
    Func<IYouTubeApi> chat = null
  )
  {
    if (_replay != null)
      return;
    _hasPlacedOverlay = hasPlacedOverlay;
    _rememberRecording = rememberRecording;
    _rememberChannel = rememberChannel;
    _directory = directory ?? (source => new ChannelDirectory(source));
    _chat = chat ?? (() => new YouTubeApi());
    if (!string.IsNullOrEmpty(savedChannel) && savedChannel.Length <= 256)
    {
      string[] parts = savedChannel.Split('|');
      _saved = YouTubeInput.Channel(parts[0]) ?? "";
      if (_saved.Length > 0 && parts.Length == 2 && YouTubeInput.IsChannelId(parts[1]))
        _canonical = parts[1];
    }
    _replay = new ChatReplay(log) { Record = record };
    Update();
  }

  public static void Stop()
  {
    Suspend();
    _saved = _canonical = Source = "";
    _rememberChannel = null;
    _directory = null;
    _chat = null;
    _replay?.Dispose();
    _replay = null;
    _hasPlacedOverlay = null;
    _rememberRecording = null;
  }

  public static bool Connect(string input)
  {
    if (_replay == null || Active || Playing)
      return false;
    string video = YouTubeInput.VideoId(input);
    if (video != null)
    {
      Begin(video, _chat);
      return true;
    }
    string channel = YouTubeInput.Channel(input);
    if (channel == null)
      return false;
    Disconnect();
    _saved = channel;
    _rememberChannel?.Invoke(channel);
    Follow();
    return true;
  }

  private static void Follow()
  {
    _resume = false;
    Source = _saved;
    string path = _canonical.Length == 0 ? _saved : "channel/" + _canonical;
    var create = _directory;
    _lastViewMs = _liveMs;
    Status = ConnectionState.Connecting;
    _follow = new ChannelFollower(() => create(path));
    _follow.Tick(_liveMs);
  }

  internal static void PlacementChanged(bool placed)
  {
    if (!placed)
    {
      // Kit.Watch reports applied changes. A thumbnail or open editor may
      // keep reading Display long after the last real placement was removed.
      Suspend();
      return;
    }
    _resume = !Active && _saved.Length > 0;
  }

  internal static int RetrySeconds => _follow?.RetrySeconds(_liveMs) ?? 0;
  internal static bool CanRetry => _follow?.CanRefresh(_liveMs) == true;

  public static void Retry() => _follow?.Refresh(_liveMs);

  internal static void Begin(string video, Func<IYouTubeApi> create)
  {
    Disconnect();
    Source = video;
    _lastViewMs = _liveMs;
    StartVideo(video, create);
  }

  private static void StartVideo(string video, Func<IYouTubeApi> create)
  {
    Video = video;
    Status = ConnectionState.Connecting;
    _connection = new ChatConnection(video, create);
  }

  private static void ClearVideo()
  {
    _opening?.Stop();
    _opening = null;
    _connection?.Stop();
    _connection = null;
    Video = "";
    if (_live.Length != 0)
      Publish(Array.Empty<ChatLine>());
  }

  private static void Suspend()
  {
    _resume = false;
    _follow?.Dispose();
    _follow = null;
    ClearVideo();
    Status = ConnectionState.Idle;
  }

  public static void Disconnect()
  {
    Suspend();
    if (_saved.Length != 0)
    {
      _saved = _canonical = "";
      _rememberChannel?.Invoke("");
    }
  }

  // One mailbox becomes authoritative. A late response stays in its old
  // mailbox, and a successful handover records one change, not a blank frame.
  private static void UseOpening()
  {
    _connection?.Stop();
    _connection = _opening;
    _opening = null;
    Video = _connection.Video;
    Status = _connection.State;
    var next = Status == ConnectionState.Live ? _connection.Take() : null;
    if (next != null || _live.Length != 0)
      Publish(next ?? Array.Empty<ChatLine>());
  }

  private static void UpdateChannel(long now)
  {
    if (_opening != null)
    {
      var state = _opening.State;
      if (Stopped(state))
      {
        _follow.Reject(now, state, _opening.RetryAfterMs);
        _opening = null;
      }
    }
    _follow.Tick(now);
    if (_canonical.Length == 0 && _follow.ChannelId != null)
    {
      _canonical = _follow.ChannelId;
      _rememberChannel?.Invoke(_saved + "|" + _canonical);
    }
    if (_follow.Video != Video)
    {
      if (_opening?.Video == _follow.Video)
        UseOpening();
      else
      {
        ClearVideo();
        if (_follow.Video.Length != 0)
          StartVideo(_follow.Video, _chat);
      }
    }
    if (_opening?.Video != _follow.Candidate)
    {
      _opening?.Stop();
      _opening = _follow.Candidate == null ? null : new ChatConnection(_follow.Candidate, _chat);
    }
    if (_opening?.State == ConnectionState.Live)
    {
      _follow.Promote(now);
      UseOpening();
    }
    if (_connection == null)
      Status = _follow.State;
  }

  public static void Update() => Update((long)(Stopwatch.GetTimestamp() * (1000.0 / Stopwatch.Frequency)));

  internal static void Update(long nowMs)
  {
    _liveMs = nowMs;
    _replay?.Tick(_liveMs);
    if (_resume && !Playing)
      Follow();
    // Grace period covers rebuilding a view or moving between the two editors.
    // Cancelling a new element must not leave an invisible polling session.
    if ((Active || _live.Length != 0) && _hasPlacedOverlay != null && _liveMs - _lastViewMs > 5000)
    {
      _lastViewMs = _liveMs;
      if (!_hasPlacedOverlay())
        Suspend();
    }
    if (_follow != null && _connection != null)
    {
      // Observe a terminal chat response before a simultaneous discovery
      // could start another connection (especially after a rate limit).
      var state = _connection.State;
      if (FinishIfStopped(state, nowMs))
        return;
      if (state == ConnectionState.Live)
        _follow.Joined();
      if (state == ConnectionState.Retrying && Status != state)
        _follow.Refresh(nowMs);
    }
    if (_follow != null)
      UpdateChannel(nowMs);
    var connection = _connection;
    if (connection == null)
      return;
    // Unconfirmed history can belong to an archived room still listed
    // during a restart. Leave it in the mailbox until the first live page.
    ChatLine[] next =
      _follow == null || _follow.HasJoined || connection.State == ConnectionState.Live ? connection.Take() : null;
    Status = connection.State;
    // The worker may have finished while we were applying the directory.
    // Never hand its final, stale mailbox to a new run.
    if (!FinishIfStopped(Status, nowMs) && next != null)
      Publish(next);
  }

  private static bool Stopped(ConnectionState state) =>
    state is not (ConnectionState.Live or ConnectionState.Connecting or ConnectionState.Retrying);

  private static bool FinishIfStopped(ConnectionState state, long nowMs)
  {
    if (!Stopped(state))
      return false;
    int pause = _connection.RetryAfterMs;
    // The two workers can both complete between Unity updates. Handle a
    // service-wide pause before detaching either terminal mailbox.
    if (_opening != null && ChannelFollower.Shared(_opening.State))
    {
      pause = Math.Max(pause, _opening.RetryAfterMs);
      if (state != ConnectionState.RateLimited)
        state = _opening.State;
    }
    _follow?.Lost(nowMs, state, pause);
    if (_opening != null && _follow?.Video == _opening.Video)
    {
      UseOpening();
      return true;
    }
    ClearVideo();
    Status = _follow?.State ?? (state == ConnectionState.Interrupted ? ConnectionState.Ended : state);
    return true;
  }

  private static void Publish(ChatLine[] next)
  {
    // Only the game thread stamps a row, once, immediately before its first display.
    foreach (var line in next)
      if (line.ArrivedMs == 0)
        line.ArrivedMs = _liveMs;
    _live = next;
    _replay?.Publish(next, _liveMs);
  }
}
