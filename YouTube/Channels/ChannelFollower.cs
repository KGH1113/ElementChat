using System;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.Channels;

// One lookup may be in flight. Only the game thread advances the selection.
// A completed task from a previous channel can never publish into this one.
internal sealed class ChannelFollower : IDisposable
{
  const int LiveMs = 8000,
    IdleMs = 15000,
    FastMs = 2000,
    StartupMs = 12000;
  readonly CancellationTokenSource stop = new();
  readonly Func<IChannelDirectory> create;
  IChannelDirectory directory;
  Task<Lookup> pending;
  long due,
    fastUntil,
    lastStarted = -10000,
    throttleUntil;
  const int MissingGraceMs = 12000;
  long missingSince = -1;
  string alternate;
  long alternateSince;
  int failures;
  bool joined,
    parallel,
    stale;
  string preferred,
    retryHead;
  ConnectionState unavailable;
  long unavailableUntil;

  // A temporary omission or reshuffle must not make a known stream look new.
  readonly string[][] listings = new string[8][];
  int listingCursor;

  // YouTube can briefly return an older listing during a restart. Keep a
  // bounded history so a stale result cannot bounce the overlay back to A.
  struct Retired
  {
    public string Id;
    public long Until;
    public int Attempts;
  }

  readonly Retired[] retired = new Retired[16];
  int cursor;

  public string Video { get; private set; } = "";
  internal string Candidate { get; private set; }
  public string ChannelId { get; private set; }
  public ConnectionState State { get; private set; } = ConnectionState.Connecting;
  internal bool Checking => pending != null;
  internal bool HasJoined => joined;

  public ChannelFollower(Func<IChannelDirectory> create) => this.create = create;

  // Mark a broadcast only after receiving a usable page. During a quick
  // restart a replacement can be listed before its chat has opened.
  public void Joined() => joined = true;

  readonly struct Lookup
  {
    public readonly string[] Videos;
    public readonly ConnectionState Failure;
    public readonly int RetryAfterMs;

    public Lookup(string[] videos, ConnectionState failure = ConnectionState.Idle, int retryAfterMs = 0)
    {
      Videos = videos;
      Failure = failure;
      RetryAfterMs = retryAfterMs;
    }
  }

  async Task<Lookup> Query()
  {
    try
    {
      stop.Token.ThrowIfCancellationRequested();
      directory ??= create();
      return new Lookup(await directory.LiveAsync(stop.Token).ConfigureAwait(false));
    }
    catch (YouTubeFailure failure)
    {
      return new Lookup(null, failure.Reason, failure.RetryAfterMs);
    }
    catch (Exception)
    {
      return new Lookup(null, ConnectionState.NetworkError);
    }
  }

  public void Tick(long now)
  {
    if (pending == null)
    {
      if (now < due || now < throttleUntil)
        return;
      lastStarted = now;
      pending = Task.Run(Query);
      return;
    }
    if (!pending.IsCompleted)
      return;
    var result = pending.GetAwaiter().GetResult();
    pending = null;
    // A stale lookup cannot select a room, but its Retry-After can still
    // outlast the limit already received by a chat reader.
    if (Shared(result.Failure))
      throttleUntil = Math.Max(throttleUntil, now + Cooldown(result.Failure, result.RetryAfterMs));
    if (stale)
    {
      stale = false;
      return;
    }
    if (result.Videos == null)
    {
      State = result.Failure;
      int wait = Math.Min(60000, 2500 << Math.Min(failures++, 5));
      if (State == ConnectionState.NotFound)
        wait = 60000;
      due = now + wait;
      return;
    }

    ChannelId = directory.ChannelId;
    failures = 0;
    Select(result.Videos, now);
    listings[listingCursor] = result.Videos;
    listingCursor = (listingCursor + 1) % listings.Length;
    due =
      now
      + (
        missingSince >= 0 || now < fastUntil ? FastMs
        : Video.Length > 0 ? LiveMs
        : IdleMs
      );
    State =
      Video.Length > 0 ? ConnectionState.Live
      : now < unavailableUntil && result.Videos.Length > 0 ? unavailable
      : now < fastUntil ? ConnectionState.Switching
      : ConnectionState.Waiting;
  }

  bool Suppressed(string id, long now)
  {
    for (int i = 0; i < retired.Length; i++)
      if (retired[i].Until > now && retired[i].Id == id)
        return true;
    return false;
  }

  long Suppress(string video, long now, int duration, bool opening)
  {
    if (video.Length == 0)
      return now;
    int slot = 0;
    while (slot < retired.Length && retired[slot].Id != video)
      slot++;
    if (slot == retired.Length)
    {
      slot = cursor;
      cursor = (cursor + 1) % retired.Length;
      retired[slot] = new Retired { Id = video };
    }
    ref Retired room = ref retired[slot];
    // A restart can appear in the Live tab a few seconds before its chat
    // opens. Back off per video so two unavailable rooms cannot cause a loop.
    if (opening)
    {
      if (now - room.Until >= 60000)
        room.Attempts = 0;
      duration = Math.Min(duration, FastMs << room.Attempts);
      room.Attempts = Math.Min(4, room.Attempts + 1);
    }
    else
      room.Attempts = 0;
    room.Until = now + duration;
    return room.Until;
  }

  long Retire(long now, int duration, bool opening = false)
  {
    long until = Suppress(Video, now, duration, opening);
    Video = "";
    joined = false;
    Candidate = retryHead = null;
    missingSince = -1;
    alternate = null;
    parallel = false;
    return until;
  }

  bool Known(string id)
  {
    foreach (var recent in listings)
      if (recent != null && Array.IndexOf(recent, id) >= 0)
        return true;
    return false;
  }

  void Select(string[] live, long now)
  {
    string first = null,
      added = null;
    bool listed = false;
    int candidates = 0;
    foreach (string id in live)
    {
      if (id == Video)
        listed = true;
      if (Suppressed(id, now))
        continue;
      candidates++;
      first ??= id;
      if (added == null && !Known(id))
        added = id;
    }

    if (Video.Length > 0)
    {
      if (listed)
      {
        missingSince = -1;
        alternate = null;
        // For a single-stream channel, prefer a genuinely new head even
        // while the previous room stays open. Once several streams coexist,
        // stay on the selected one until it ends or leaves the live tab.
        // A new room can be listed before YouTube enables its chat. While
        // the current room is healthy and still listed, confirm the new one
        // without shutting down the old reader or clearing replay state.
        bool newHead = added != null && first == added && !parallel;
        if (joined && (newHead || (retryHead != null && first == retryHead)))
        {
          if (Candidate != first)
          {
            Candidate = retryHead = first;
            fastUntil = now + 30000;
          }
          return;
        }
        if (retryHead != null && !Known(retryHead) && Array.IndexOf(live, retryHead) < 0)
          Candidate = retryHead = null;
        if (!newHead)
        {
          if (added != null)
            fastUntil = now + 30000;
          parallel = candidates > 1;
          return;
        }
      }
      else if (added == null && (retryHead == null || first != retryHead))
      {
        // Empty indexes can be cached. Only give up the working connection
        // after a sustained absence; a new broadcast skips this grace period.
        if (missingSince < 0)
          missingSince = now;
        // Two consecutive listings with another viable room are stronger
        // evidence than an empty index. Still reject a single cached result.
        if (first != alternate)
        {
          alternate = first;
          alternateSince = now;
        }
        if (now - missingSince < MissingGraceMs && (first == null || now - alternateSince < FastMs))
          return;
      }
      Retire(now, first == null ? 0 : 120000);
      fastUntil = now + 30000;
    }
    string prior =
      preferred != null && !Suppressed(preferred, now) && Array.IndexOf(live, preferred) >= 0 ? preferred : null;
    Video = added ?? prior ?? first ?? "";
    preferred = null;
    if (Video.Length > 0)
    {
      // The fallback may have disappeared while the service was throttled.
      // A head selected as the primary must not also open as a candidate.
      if (Video == retryHead || prior == null)
        retryHead = null;
      unavailableUntil = 0;
      // Retired IDs can remain listed through several successive restarts.
      foreach (string id in live)
        if (id != Video && !Suppressed(id, now))
        {
          parallel = true;
          break;
        }
      // A new stream can be replaced just after its first successful
      // handshake. Check it more often briefly, not for the whole session.
      if (!parallel)
        fastUntil = Math.Max(fastUntil, now + StartupMs);
    }
  }

  internal int RetrySeconds(long now) => (int)((Math.Max(0, throttleUntil - now) + 999) / 1000);

  internal bool CanRefresh(long now) => !stale && now >= throttleUntil;

  public void Refresh(long now)
  {
    if (!CanRefresh(now))
      return;
    if (Video.Length == 0)
      State = ConnectionState.Connecting;
    if (pending == null)
      due = Math.Max(now, lastStarted + 1000);
  }

  internal void Promote(long now)
  {
    string ready = Candidate;
    Retire(now, 120000);
    Video = ready;
    joined = true;
    fastUntil = now + 30000;
    State = ConnectionState.Live;
  }

  static int Cooldown(ConnectionState reason, int retryAfterMs) =>
    reason switch
    {
      ConnectionState.Ended => 120000,
      ConnectionState.Forbidden or ConnectionState.RateLimited => Math.Max(60000, retryAfterMs),
      ConnectionState.Disabled
      or ConnectionState.WebChanged
      or ConnectionState.NotFound
      or ConnectionState.Interrupted => 30000,
      _ => 5000,
    };

  static bool Unready(ConnectionState reason) =>
    reason
      is ConnectionState.Disabled
        or ConnectionState.WebChanged
        or ConnectionState.NotFound
        or ConnectionState.Interrupted;

  internal static bool Shared(ConnectionState reason) =>
    reason is ConnectionState.RateLimited or ConnectionState.Forbidden;

  internal void Reject(long now, ConnectionState reason, int retryAfterMs = 0)
  {
    string failed = Candidate;
    if (failed == null)
      return;
    Candidate = null;
    Suppress(failed, now, Cooldown(reason, retryAfterMs), Unready(reason));
    if (Shared(reason))
    {
      // Both readers must stop. After the service deadline, only restore
      // the former room if a fresh lookup still says it is live.
      preferred = Video;
      Lost(now, reason, retryAfterMs);
    }
    retryHead = reason == ConnectionState.Ended ? null : failed;
    fastUntil = now + 30000;
  }

  public void Lost(long now, ConnectionState reason, int retryAfterMs = 0)
  {
    int cooldown = Cooldown(reason, retryAfterMs);
    string candidate = Candidate;
    // A broken continuation is not proof a video ended. If the channel
    // still lists it, retry just like a newly opened room (2, 4, 8… s).
    long until = Retire(now, cooldown, reason == ConnectionState.Interrupted || (!joined && Unready(reason)));
    fastUntil = now + 30000;
    if (Shared(reason))
    {
      throttleUntil = due = Math.Max(throttleUntil, now + cooldown);
      stale = pending != null;
    }
    else if (candidate != null)
    {
      Video = candidate;
      State = ConnectionState.Connecting;
      return;
    }
    else
      Refresh(now);
    unavailable = reason switch
    {
      ConnectionState.Ended or ConnectionState.Interrupted => ConnectionState.Switching,
      ConnectionState.NotFound => ConnectionState.Disabled,
      _ => reason,
    };
    unavailableUntil = unavailable == ConnectionState.Switching ? 0 : until;
    State = unavailable;
  }

  public void Dispose()
  {
    var work = pending;
    // Cancellation can synchronously tear down a socket on Unity Mono.
    _ = Task.Run(async () =>
    {
      try
      {
        stop.Cancel();
        if (work != null)
          await work.ConfigureAwait(false);
      }
      finally
      {
        directory?.Dispose();
        stop.Dispose();
      }
    });
  }
}
