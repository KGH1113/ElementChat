using System;
using ElementChat.Chat;

namespace ElementChat.YouTube.Channels;

// Follows a channel: asks for its live streams, lets the selection decide which
// to read and reports the state. Only the game thread advances it.
internal sealed class ChannelFollower : IDisposable
{
  private readonly ChannelLookup _lookup;
  private readonly LookupSchedule _schedule = new();
  private readonly StreamSelection _selection = new();
  private ConnectionState _unavailable;
  private long _unavailableUntil;

  public string Video => _selection.Video;
  public string Candidate => _selection.Candidate;
  public string ChannelId { get; private set; }
  public ConnectionState State { get; private set; } = ConnectionState.Connecting;
  public bool Checking => _lookup.Running;
  public bool HasJoined => _selection.Joined;

  public ChannelFollower(Func<IChannelDirectory> create) => _lookup = new ChannelLookup(create);

  public void Joined() => _selection.MarkJoined();

  public void Tick(long now)
  {
    if (!_lookup.Running)
    {
      if (!_schedule.Due(now))
        return;
      _schedule.Started(now);
      _lookup.Start();
      return;
    }
    if (!_lookup.TryFinish(out var result, out bool discarded))
      return;
    // A stale lookup cannot select a room, but its Retry-After can still
    // outlast the limit already received by a chat reader.
    if (Shared(result.Failure))
      _schedule.Throttle(now, StreamFailures.Cooldown(result.Failure, result.RetryAfterMs));
    if (discarded)
      return;
    if (result.Videos == null)
    {
      State = result.Failure;
      _schedule.Failed(now, result.Failure);
      return;
    }
    Follow(result.Videos, now);
  }

  private void Follow(string[] live, long now)
  {
    ChannelId = _lookup.ChannelId;
    var pace = _selection.Take(live, now);
    if (pace == StreamSelection.Pace.Changing)
      _schedule.WatchChange(now);
    else if (pace == StreamSelection.Pace.Starting)
      _schedule.WatchStartup(now);
    bool selected = Video.Length > 0;
    if (selected)
      _unavailableUntil = 0;
    _schedule.Succeeded(now, _selection.Missing, selected);
    State =
      selected ? ConnectionState.Live
      : now < _unavailableUntil && live.Length > 0 ? _unavailable
      : _schedule.Hurrying(now) ? ConnectionState.Switching
      : ConnectionState.Waiting;
  }

  public int RetrySeconds(long now) => _schedule.RetrySeconds(now);

  public bool CanRefresh(long now) => !_lookup.Discarding && !_schedule.Throttled(now);

  public void Refresh(long now)
  {
    if (!CanRefresh(now))
      return;
    if (Video.Length == 0)
      State = ConnectionState.Connecting;
    if (!_lookup.Running)
      _schedule.Hasten(now);
  }

  public void Promote(long now)
  {
    _selection.Promote(now);
    _schedule.WatchChange(now);
    State = ConnectionState.Live;
  }

  public static bool Shared(ConnectionState reason) => StreamFailures.Shared(reason);

  // The candidate's chat did not open.
  public void Reject(long now, ConnectionState reason, int retryAfterMs = 0)
  {
    string failed = _selection.DropCandidate(now, reason, retryAfterMs);
    if (failed == null)
      return;
    if (Shared(reason))
    {
      // Both readers must stop. After the service deadline, only restore
      // the former room if a fresh lookup still says it is live.
      _selection.PreferCurrent();
      Lost(now, reason, retryAfterMs);
    }
    _selection.RetryAsHead(reason == ConnectionState.Ended ? null : failed);
    _schedule.WatchChange(now);
  }

  // The selected stream's chat is gone.
  public void Lost(long now, ConnectionState reason, int retryAfterMs = 0)
  {
    int cooldown = StreamFailures.Cooldown(reason, retryAfterMs);
    string candidate = Candidate;
    // A broken continuation is not proof a video ended. If the channel
    // still lists it, retry just like a newly opened room (2, 4, 8… s).
    bool opening = reason == ConnectionState.Interrupted || (!_selection.Joined && StreamFailures.Unready(reason));
    long until = _selection.Retire(now, cooldown, opening);
    _schedule.WatchChange(now);
    if (Shared(reason))
    {
      _schedule.Pause(now, cooldown);
      _lookup.Discard();
    }
    else if (candidate != null)
    {
      _selection.Adopt(candidate);
      State = ConnectionState.Connecting;
      return;
    }
    else
      Refresh(now);
    _unavailable = StreamFailures.Unavailable(reason);
    _unavailableUntil = _unavailable == ConnectionState.Switching ? 0 : until;
    State = _unavailable;
  }

  public void Dispose() => _lookup.Dispose();
}
