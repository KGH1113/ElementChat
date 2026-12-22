using System;
using ElementChat.Chat;

namespace ElementChat.YouTube.Channels;

// Follows a channel: asks for its live streams, lets the selection decide which
// to read and reports the state. Only the game thread advances it.
internal sealed class ChannelFollower : IDisposable
{
  readonly ChannelLookup lookup;
  readonly LookupSchedule schedule = new();
  readonly StreamSelection selection = new();
  ConnectionState unavailable;
  long unavailableUntil;

  public string Video => selection.Video;
  internal string Candidate => selection.Candidate;
  public string ChannelId { get; private set; }
  public ConnectionState State { get; private set; } = ConnectionState.Connecting;
  internal bool Checking => lookup.Running;
  internal bool HasJoined => selection.Joined;

  public ChannelFollower(Func<IChannelDirectory> create) => lookup = new ChannelLookup(create);

  public void Joined() => selection.MarkJoined();

  public void Tick(long now)
  {
    if (!lookup.Running)
    {
      if (!schedule.Due(now))
        return;
      schedule.Started(now);
      lookup.Start();
      return;
    }
    if (!lookup.TryFinish(out var result, out bool discarded))
      return;
    // A stale lookup cannot select a room, but its Retry-After can still
    // outlast the limit already received by a chat reader.
    if (Shared(result.Failure))
      schedule.Throttle(now, StreamFailures.Cooldown(result.Failure, result.RetryAfterMs));
    if (discarded)
      return;
    if (result.Videos == null)
    {
      State = result.Failure;
      schedule.Failed(now, result.Failure);
      return;
    }
    Follow(result.Videos, now);
  }

  void Follow(string[] live, long now)
  {
    ChannelId = lookup.ChannelId;
    var pace = selection.Take(live, now);
    if (pace == StreamSelection.Pace.Changing)
      schedule.WatchChange(now);
    else if (pace == StreamSelection.Pace.Starting)
      schedule.WatchStartup(now);
    bool selected = Video.Length > 0;
    if (selected)
      unavailableUntil = 0;
    schedule.Succeeded(now, selection.Missing, selected);
    State =
      selected ? ConnectionState.Live
      : now < unavailableUntil && live.Length > 0 ? unavailable
      : schedule.Hurrying(now) ? ConnectionState.Switching
      : ConnectionState.Waiting;
  }

  internal int RetrySeconds(long now) => schedule.RetrySeconds(now);

  internal bool CanRefresh(long now) => !lookup.Discarding && !schedule.Throttled(now);

  public void Refresh(long now)
  {
    if (!CanRefresh(now))
      return;
    if (Video.Length == 0)
      State = ConnectionState.Connecting;
    if (!lookup.Running)
      schedule.Hasten(now);
  }

  internal void Promote(long now)
  {
    selection.Promote(now);
    schedule.WatchChange(now);
    State = ConnectionState.Live;
  }

  internal static bool Shared(ConnectionState reason) => StreamFailures.Shared(reason);

  // The candidate's chat did not open.
  internal void Reject(long now, ConnectionState reason, int retryAfterMs = 0)
  {
    string failed = selection.DropCandidate(now, reason, retryAfterMs);
    if (failed == null)
      return;
    if (Shared(reason))
    {
      // Both readers must stop. After the service deadline, only restore
      // the former room if a fresh lookup still says it is live.
      selection.PreferCurrent();
      Lost(now, reason, retryAfterMs);
    }
    selection.RetryAsHead(reason == ConnectionState.Ended ? null : failed);
    schedule.WatchChange(now);
  }

  // The selected stream's chat is gone.
  public void Lost(long now, ConnectionState reason, int retryAfterMs = 0)
  {
    int cooldown = StreamFailures.Cooldown(reason, retryAfterMs);
    string candidate = Candidate;
    // A broken continuation is not proof a video ended. If the channel
    // still lists it, retry just like a newly opened room (2, 4, 8… s).
    bool opening = reason == ConnectionState.Interrupted || (!selection.Joined && StreamFailures.Unready(reason));
    long until = selection.Retire(now, cooldown, opening);
    schedule.WatchChange(now);
    if (Shared(reason))
    {
      schedule.Pause(now, cooldown);
      lookup.Discard();
    }
    else if (candidate != null)
    {
      selection.Adopt(candidate);
      State = ConnectionState.Connecting;
      return;
    }
    else
      Refresh(now);
    unavailable = StreamFailures.Unavailable(reason);
    unavailableUntil = unavailable == ConnectionState.Switching ? 0 : until;
    State = unavailable;
  }

  public void Dispose() => lookup.Dispose();
}
