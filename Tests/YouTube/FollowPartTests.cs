using ElementChat.Chat;
using ElementChat.YouTube.Channels;
using static ElementChat.Tests.Support.Asserts;
using static ElementChat.Tests.Support.FollowFixture;
using Pace = ElementChat.YouTube.Channels.StreamSelection.Pace;

namespace ElementChat.Tests.YouTube;

// The follower's parts, each with plain values and no lookup running.
internal static class FollowPartTests
{
  public static void Run()
  {
    Failures();
    Schedule();
    History();
    Cooldowns();
    Absence();
    Selection();
    Candidates();
  }

  private static void Failures()
  {
    Check(StreamFailures.Cooldown(ConnectionState.Ended, 0) == 120000, "An ended stream rests two minutes");
    Check(
      StreamFailures.Cooldown(ConnectionState.RateLimited, 1000) == 60000
        && StreamFailures.Cooldown(ConnectionState.Forbidden, 90000) == 90000,
      "A refusal waits at least a minute, or as long as asked"
    );
    Check(
      StreamFailures.Cooldown(ConnectionState.Disabled, 0) == 30000
        && StreamFailures.Cooldown(ConnectionState.NetworkError, 0) == 5000,
      "Unready and transient cooldowns"
    );
    Check(
      StreamFailures.Unavailable(ConnectionState.Interrupted) == ConnectionState.Switching
        && StreamFailures.Unavailable(ConnectionState.NotFound) == ConnectionState.Disabled
        && StreamFailures.Unavailable(ConnectionState.RateLimited) == ConnectionState.RateLimited,
      "What a lost chat shows"
    );
  }

  private static void Schedule()
  {
    var schedule = new LookupSchedule();
    Check(schedule.Due(0), "Ask at once");
    schedule.Succeeded(0, missing: false, live: true);
    Check(!schedule.Due(7999) && schedule.Due(8000), "Live cadence");
    schedule.Succeeded(0, missing: false, live: false);
    Check(!schedule.Due(14999) && schedule.Due(15000), "Idle cadence");
    schedule.Succeeded(0, missing: true, live: true);
    Check(!schedule.Due(1999) && schedule.Due(2000), "Fast while the stream is missing");
    schedule.WatchChange(10000);
    schedule.WatchStartup(10000);
    Check(schedule.Hurrying(39999) && !schedule.Hurrying(40000), "A startup watch never shortens a change watch");

    long now = 100000;
    foreach (int wait in new[] { 2500, 5000, 10000, 20000, 40000, 60000, 60000 })
    {
      schedule.Failed(now, ConnectionState.NetworkError);
      Check(!schedule.Due(now + wait - 1) && schedule.Due(now + wait), "Back off " + wait);
    }
    schedule.Succeeded(now, missing: false, live: false);
    schedule.Failed(now, ConnectionState.NetworkError);
    Check(schedule.Due(now + 2500), "A success resets the backoff");
    schedule.Failed(now, ConnectionState.NotFound);
    Check(!schedule.Due(now + 59999), "A missing channel waits the longest");

    var paused = new LookupSchedule();
    paused.Succeeded(0, missing: false, live: true);
    paused.Throttle(0, 5000);
    Check(!paused.Due(5000) && paused.Due(8000), "A throttle keeps the planned time");
    paused.Pause(0, 60000);
    paused.Throttle(0, 1000);
    Check(paused.Throttled(59999) && paused.Due(60000), "A pause moves the plan to the service deadline");
    Check(paused.RetrySeconds(1) == 60 && paused.RetrySeconds(70000) == 0, "Remaining pause");
    paused.Started(70000);
    paused.Hasten(70100);
    Check(!paused.Due(70999) && paused.Due(71000), "A manual check at most once a second");
  }

  private static void History()
  {
    var history = new ListingHistory();
    history.Remember(new[] { A });
    for (int i = 0; i < 7; i++)
      history.Remember(new[] { B });
    Check(history.Contains(A) && history.Contains(B) && !history.Contains(C), "Eight listings are remembered");
    history.Remember(new[] { B });
    Check(!history.Contains(A), "The ninth forgets the first");
  }

  private static void Cooldowns()
  {
    var cooldowns = new StreamCooldowns();
    Check(cooldowns.Rest("", 5, 1000, false) == 5, "No stream, no rest");
    Check(cooldowns.Rest(A, 0, 1000, false) == 1000, "Rest for the duration");
    Check(cooldowns.Resting(A, 999) && !cooldowns.Resting(A, 1000) && !cooldowns.Resting(B, 0), "Resting");
    long now = 100000;
    foreach (int wait in new[] { 2000, 4000, 8000, 16000, 30000 })
    {
      Check(cooldowns.Rest(B, now, 30000, true) == now + wait, "Opening backoff " + wait);
      now += wait;
    }
    Check(cooldowns.Rest(B, now + 60000, 30000, true) == now + 62000, "A minute of quiet restores the budget");
    for (int i = 0; i < 16; i++)
      cooldowns.Rest("other-" + i, now, 1000000, false);
    Check(!cooldowns.Resting(B, now + 60000), "The history is bounded");
  }

  private static void Absence()
  {
    var grace = new AbsenceGrace();
    Check(!grace.Active && grace.Tolerates(null, 0) && grace.Active, "Start the grace period");
    Check(grace.Tolerates(null, 11999) && !grace.Tolerates(null, 12000), "An empty listing needs the whole grace");
    grace.Clear();
    Check(!grace.Active, "Cleared");
    Check(grace.Tolerates(B, 20000) && grace.Tolerates(C, 22000), "A different replacement restarts confirmation");
    Check(grace.Tolerates(C, 23999) && !grace.Tolerates(C, 24000), "The same replacement twice confirms");
  }

  private static void Selection()
  {
    var selection = new StreamSelection();
    Check(selection.Take(new string[0], 0) == Pace.Unchanged && selection.Video == "", "Nothing live");
    Check(selection.Take(new[] { A }, 1000) == Pace.Starting && selection.Video == A, "A lone stream starts");
    Check(selection.Take(new[] { A }, 2000) == Pace.Unchanged, "Stable");
    Check(selection.Take(new[] { B, A }, 3000) == Pace.Changing && selection.Video == B, "A new head replaces");
    Check(selection.Take(new[] { A, B }, 4000) == Pace.Unchanged && selection.Video == B, "Reorder is not news");
    Check(selection.Take(new string[0], 5000) == Pace.Unchanged && selection.Missing, "Grace for an omission");
    Check(
      selection.Take(new string[0], 17000) == Pace.Changing && selection.Video == "" && !selection.Missing,
      "Sustained absence retires"
    );

    var several = new StreamSelection();
    Check(several.Take(new[] { A, B }, 0) == Pace.Unchanged && several.Video == A, "Parallel streams");
    Check(several.Retire(100, 1000) == 1100 && several.Video == "", "Retire reports the end of the rest");
    Check(several.Take(new[] { A, B }, 200) == Pace.Starting && several.Video == B, "Skip a resting stream");
  }

  private static void Candidates()
  {
    var selection = new StreamSelection();
    selection.Take(new[] { A }, 0);
    selection.MarkJoined();
    Check(
      selection.Take(new[] { B, A }, 1000) == Pace.Changing && selection.Video == A && selection.Candidate == B,
      "Open the new head next to the healthy stream"
    );
    Check(selection.Take(new[] { B, A }, 2000) == Pace.Unchanged && selection.Candidate == B, "Offer it once");
    Check(
      selection.DropCandidate(3000, ConnectionState.Disabled, 0) == B && selection.Candidate == null,
      "Drop a failed candidate"
    );
    Check(selection.DropCandidate(3000, ConnectionState.Disabled, 0) == null, "Nothing left to drop");
    selection.RetryAsHead(B);
    selection.Take(new[] { B, A }, 4000);
    Check(selection.Candidate == null, "Not while it rests");
    selection.Take(new[] { B, A }, 5000);
    Check(selection.Candidate == B, "Offer it again after the rest");
    selection.Promote(6000);
    Check(selection.Video == B && selection.Candidate == null && selection.Joined, "Promoted");

    var recovered = new StreamSelection();
    recovered.Take(new[] { A, B }, 0);
    recovered.PreferCurrent();
    recovered.Retire(100, 1000);
    recovered.Take(new[] { B, A }, 5000);
    Check(recovered.Video == A, "Prefer the former stream if it is still listed");
  }
}
