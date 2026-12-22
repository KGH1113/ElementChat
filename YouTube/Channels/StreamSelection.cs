using System;
using ElementChat.Chat;

namespace ElementChat.YouTube.Channels;

// Which stream to read, and which one to open next to it. Only listings and
// reports from the readers change it.
internal sealed class StreamSelection
{
  const int RetiredMs = 120000;

  // How closely the channel should be watched after a listing.
  internal enum Pace
  {
    Unchanged,
    Starting,
    Changing,
  }

  // What one listing says about the current choice.
  readonly struct Survey
  {
    public readonly bool Listed; // the selected stream is still there
    public readonly string First, // the first stream that is not resting
      Added; // the first of those that no recent listing had
    public readonly int Open; // how many are not resting

    public Survey(bool listed, string first, string added, int open)
    {
      Listed = listed;
      First = first;
      Added = added;
      Open = open;
    }
  }

  readonly StreamCooldowns cooldowns = new();
  readonly ListingHistory history = new();
  readonly AbsenceGrace absence = new();
  bool parallel;
  string preferred,
    retryHead;

  internal string Video { get; private set; } = "";
  internal string Candidate { get; private set; }
  internal bool Joined { get; private set; }
  internal bool Missing => absence.Active;

  // Mark a broadcast only after receiving a usable page. During a quick
  // restart a replacement can be listed before its chat has opened.
  internal void MarkJoined() => Joined = true;

  internal Pace Take(string[] live, long now)
  {
    var pace = Choose(live, now);
    history.Remember(live);
    return pace;
  }

  Pace Choose(string[] live, long now)
  {
    var seen = Read(live, now);
    var pace = Pace.Unchanged;
    if (Video.Length > 0)
    {
      if (seen.Listed)
      {
        if (KeepListed(live, seen) is Pace kept)
          return kept;
      }
      else if (KeepMissing(seen, now))
        return Pace.Unchanged;
      Retire(now, seen.First == null ? 0 : RetiredMs);
      pace = Pace.Changing;
    }
    return Pick(live, seen, now, pace);
  }

  Survey Read(string[] live, long now)
  {
    string first = null,
      added = null;
    bool listed = false;
    int open = 0;
    foreach (string id in live)
    {
      if (id == Video)
        listed = true;
      if (cooldowns.Resting(id, now))
        continue;
      open++;
      first ??= id;
      if (added == null && !history.Contains(id))
        added = id;
    }
    return new Survey(listed, first, added, open);
  }

  // Null when a new head replaces the selected stream although it is listed.
  Pace? KeepListed(string[] live, in Survey seen)
  {
    absence.Clear();
    // For a single-stream channel, prefer a genuinely new head even
    // while the previous room stays open. Once several streams coexist,
    // stay on the selected one until it ends or leaves the live tab.
    // A new room can be listed before YouTube enables its chat. While
    // the current room is healthy and still listed, confirm the new one
    // without shutting down the old reader or clearing replay state.
    bool newHead = seen.Added != null && seen.First == seen.Added && !parallel;
    if (Joined && (newHead || (retryHead != null && seen.First == retryHead)))
      return Offer(seen.First);
    if (retryHead != null && !history.Contains(retryHead) && Array.IndexOf(live, retryHead) < 0)
      Candidate = retryHead = null;
    if (newHead)
      return null;
    parallel = seen.Open > 1;
    return seen.Added != null ? Pace.Changing : Pace.Unchanged;
  }

  Pace Offer(string head)
  {
    if (Candidate == head)
      return Pace.Unchanged;
    Candidate = retryHead = head;
    return Pace.Changing;
  }

  bool KeepMissing(in Survey seen, long now) =>
    seen.Added == null && (retryHead == null || seen.First != retryHead) && absence.Tolerates(seen.First, now);

  // Chooses the stream to read when none is selected.
  Pace Pick(string[] live, in Survey seen, long now, Pace pace)
  {
    string prior =
      preferred != null && !cooldowns.Resting(preferred, now) && Array.IndexOf(live, preferred) >= 0 ? preferred : null;
    Video = seen.Added ?? prior ?? seen.First ?? "";
    preferred = null;
    if (Video.Length == 0)
      return pace;
    // The fallback may have disappeared while the service was throttled.
    // A head selected as the primary must not also open as a candidate.
    if (Video == retryHead || prior == null)
      retryHead = null;
    // Retired IDs can remain listed through several successive restarts.
    foreach (string id in live)
      if (id != Video && !cooldowns.Resting(id, now))
      {
        parallel = true;
        break;
      }
    // A new stream can be replaced just after its first successful
    // handshake. Check it more often briefly, not for the whole session.
    return !parallel && pace == Pace.Unchanged ? Pace.Starting : pace;
  }

  // Gives up the selected stream and returns when it may be taken again.
  internal long Retire(long now, int duration, bool opening = false)
  {
    long until = cooldowns.Rest(Video, now, duration, opening);
    Video = "";
    Joined = false;
    Candidate = retryHead = null;
    absence.Clear();
    parallel = false;
    return until;
  }

  // The candidate's chat answered, so it takes over.
  internal void Promote(long now)
  {
    string ready = Candidate;
    Retire(now, RetiredMs);
    Video = ready;
    Joined = true;
  }

  // Selects a candidate that was still opening when the primary was lost.
  internal void Adopt(string video) => Video = video;

  // Rests the candidate that failed to open and returns it, or null without one.
  internal string DropCandidate(long now, ConnectionState reason, int retryAfterMs)
  {
    string failed = Candidate;
    if (failed == null)
      return null;
    Candidate = null;
    cooldowns.Rest(failed, now, StreamFailures.Cooldown(reason, retryAfterMs), StreamFailures.Unready(reason));
    return failed;
  }

  // Take the current stream again if the next listing still has it.
  internal void PreferCurrent() => preferred = Video;

  // Open this stream again as soon as it has rested and leads the listing.
  internal void RetryAsHead(string video) => retryHead = video;
}
