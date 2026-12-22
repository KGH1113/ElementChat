using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.Web;
using static ElementChat.Tests.Support.Asserts;
using static ElementChat.Tests.Support.FollowFixture;

namespace ElementChat.Tests.YouTube;

internal static class FollowTests
{
  private static void Probe(ChannelFollower f, long now)
  {
    f.Tick(now);
    Check(f.Checking, "Expected a scheduled lookup at " + now);
    Check(
      SpinWait.SpinUntil(
        () =>
        {
          f.Tick(now);
          return !f.Checking;
        },
        3000
      ),
      "Channel lookup stalled"
    );
  }

  private static void Selection()
  {
    var dir = new Listing();
    using var f = new ChannelFollower(() => dir);
    Probe(f, 0);
    Check(f.Video == "" && f.State == ConnectionState.Waiting, "Wait offline");
    for (int i = 1; i < 15000; i++)
      f.Tick(i);
    Check(dir.Calls == 1 && !f.Checking, "No per-frame requests");
    dir.Live = new[] { A };
    Probe(f, 15000);
    Check(f.Video == A, "Found the first stream");
    dir.Live = new[] { B, A };
    Probe(f, 23000);
    Check(f.Video == B, "Restart while old chat still answers");
    dir.Live = new[] { A };
    Probe(f, 25000);
    Check(f.Video == B, "Reject a single stale listing");
    dir.Live = new[] { C, A, B };
    Probe(f, 27000);
    Check(f.Video == C, "Two rapid restarts");
    dir.Live = new[] { B, C, A };
    Probe(f, 29000);
    Check(f.Video == C, "Do not follow an ordering change");
    f.Lost(29200, ConnectionState.Ended);
    Probe(f, 30000);
    Check(f.Video == "" && f.State == ConnectionState.Switching, "Never bounce back to ended IDs");
    dir.Live = new[] { "new-live-44", C };
    Probe(f, 32000);
    Check(f.Video == "new-live-44", "Pick new stream after final chat event");
    dir.Error = ConnectionState.NetworkError;
    Probe(f, 34000);
    Check(f.Video == "new-live-44", "Keep working chat during a directory outage");
    dir.Error = ConnectionState.Idle;
    dir.Live = Array.Empty<string>();
    Probe(f, 36500);
    Check(f.Video == "new-live-44", "Grace for an empty index");
    Probe(f, 38500);
    Check(f.Video == "new-live-44", "Two stale results alone are insufficient");
    Probe(f, 48500);
    Check(f.Video == "" && f.State == ConnectionState.Switching, "Stop orphan chat after confirmed loss");
    dir.Error = ConnectionState.RateLimited;
    Probe(f, 50500);
    Check(!f.CanRefresh(54000) && f.CanRefresh(110500), "Manual check follows the service backoff");
    f.Refresh(54000);
    f.Tick(110499);
    Check(!f.Checking, "Respect rate limit on manual checks");
    dir.Error = ConnectionState.Idle;
    Probe(f, 110500);
    Check(f.State == ConnectionState.Waiting, "Recover from rate limit");

    dir.Live = new[] { A, B };
    using var multi = new ChannelFollower(() => dir);
    Probe(multi, 0);
    dir.Live = new[] { B, A };
    Probe(multi, 8000);
    Check(multi.Video == A, "Reordering parallel streams must not switch chat");
    multi.Lost(9000, ConnectionState.Disabled);
    Probe(multi, 9000);
    Check(multi.Video == B, "Another live has chat");
    dir.Live = new[] { A, B };
    Probe(multi, 11000);
    Check(multi.Video == B, "Do not prefer disabled chat");
  }

  private static void MultipleStreams()
  {
    var dir = new Listing { Live = new[] { A } };
    using var f = new ChannelFollower(() => dir);
    Probe(f, 0);
    dir.Live = new[] { A, B };
    Probe(f, 8000);
    Check(f.Video == A, "A secondary live does not replace a working main stream");
    dir.Live = new[] { C, B, A };
    Probe(f, 10000);
    Check(f.Video == A, "A multi-stream channel keeps its current selection");
    dir.Live = new[] { A };
    Probe(f, 12000);
    dir.Live = new[] { B, A };
    Probe(f, 14000);
    Check(f.Video == A, "A brief omission cannot manufacture a new head");
    dir.Live = Array.Empty<string>();
    Probe(f, 16000);
    Probe(f, 18000);
    dir.Live = new[] { A };
    Probe(f, 20000);
    Check(f.Video == A, "Keep the same chat across a short empty index");
    dir.Live = Array.Empty<string>();
    Probe(f, 22000);
    Probe(f, 34000);
    Check(f.Video == "", "Sustained absence ends the current chat");
    dir.Live = new[] { A };
    Probe(f, 36000);
    Check(f.Video == A, "A temporarily missing encoder can return with the same ID");
    f.Lost(36100, ConnectionState.Disabled);
    Probe(f, 37000);
    Check(f.Video == "" && f.State == ConnectionState.Disabled, "Explain unavailable chat while waiting");
    dir.Live = new[] { B, A };
    Probe(f, 39000);
    Check(f.Video == B, "Disabled chat does not block another stream");

    dir.Live = new[] { A, B };
    using var limit = new ChannelFollower(() => dir);
    Probe(limit, 0);
    dir.Gate = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
    limit.Tick(8000);
    Check(limit.Checking, "Concurrent query started");
    limit.Lost(8050, ConnectionState.RateLimited);
    dir.Gate.SetResult(new[] { B });
    Check(
      SpinWait.SpinUntil(
        () =>
        {
          limit.Tick(8100);
          return !limit.Checking;
        },
        3000
      ),
      "Old result completes"
    );
    dir.Gate = null;
    limit.Refresh(20000);
    limit.Tick(68049);
    Check(
      limit.State == ConnectionState.RateLimited && limit.Video == "" && !limit.Checking,
      "A chat rate limit covers other videos and pending results"
    );
    dir.Live = new[] { B };
    Probe(limit, 68050);
    Check(limit.Video == B, "Recovery after a chat rate limit");
    dir.Gate = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
    limit.Tick(76050);
    limit.Lost(76100, ConnectionState.RateLimited);
    dir.Gate.SetException(new YouTubeFailure(ConnectionState.RateLimited, 429, 90000));
    Check(
      SpinWait.SpinUntil(
        () =>
        {
          limit.Tick(76200);
          return !limit.Checking;
        },
        3000
      ),
      "Complete a concurrent directory failure"
    );
    Check(limit.RetrySeconds(76200) == 90, "A stale directory response can extend a service cooldown");
  }

  private static void ServerPause()
  {
    var directory = new Listing { Error = ConnectionState.RateLimited, RetryAfterMs = 125500 };
    using var waiting = new ChannelFollower(() => directory);
    Probe(waiting, 100);
    Check(waiting.RetrySeconds(100) == 126 && waiting.RetrySeconds(600) == 125, "Round remaining delay up");
    directory.Error = ConnectionState.Idle;
    directory.Live = new[] { B };
    waiting.Refresh(65000);
    waiting.Tick(125599);
    Check(!waiting.Checking && waiting.Video == "" && directory.Calls == 1, "No early manual retry");
    Probe(waiting, 125600);
    Check(waiting.Video == B, "Resume at the service deadline");
  }

  private static void FailedReplacement()
  {
    foreach (var failure in new[] { ConnectionState.Disabled, ConnectionState.RateLimited, ConnectionState.Forbidden })
    {
      var dir = new Listing { Live = new[] { A } };
      using var f = new ChannelFollower(() => dir);
      Probe(f, 0);
      f.Joined();
      dir.Live = new[] { B, A };
      Probe(f, 8000);
      Check(f.Video == A && f.Candidate == B, "Keep the healthy room while opening a fresh head");
      f.Reject(8050, failure);
      if (failure == ConnectionState.Disabled)
      {
        Probe(f, 10000);
        Check(f.Video == A && f.Candidate == null, "Do not reopen before the cooldown");
        Probe(f, 12000);
      }
      else
      {
        f.Refresh(9010);
        f.Tick(68049);
        Check(!f.Checking && f.Video == "", "Fallback honors server limits");
        Probe(f, 68050);
        f.Joined();
        Probe(f, 76050);
      }
      Check(f.Video == A && f.Candidate == B, "An unchanged listing retries an unready room after " + failure);
      f.Promote(76100);
      Check(f.Video == B && f.Candidate == null, "Only a confirmed chat replaces A");
    }

    var tail = new Listing { Live = new[] { A } };
    using var restart = new ChannelFollower(() => tail);
    Probe(restart, 0);
    restart.Joined();
    tail.Live = new[] { A, B };
    Probe(restart, 8000);
    tail.Live = new[] { B };
    Probe(restart, 10000);
    Check(restart.Video == A, "One incomplete listing is inconclusive");
    Probe(restart, 12000);
    Check(restart.Video == B, "A broadcast previously listed second can become the replacement");
    restart.Joined();
    restart.Lost(12200, ConnectionState.Ended);
    tail.Live = new[] { A, B };
    Probe(restart, 13000);
    Check(restart.Video == "", "No stale fallback after a confirmed handover");

    var missing = new Listing { Live = new[] { A } };
    using var ended = new ChannelFollower(() => missing);
    Probe(ended, 0);
    ended.Joined();
    missing.Live = new[] { B, A };
    Probe(ended, 8000);
    ended.Reject(8100, ConnectionState.Disabled);
    missing.Live = new[] { B };
    Probe(ended, 10000);
    Probe(ended, 12000);
    Check(ended.Video == B, "If only B is still listed, use the replacement once it opens");

    var interrupt = new Listing { Live = new[] { A } };
    using var racing = new ChannelFollower(() => interrupt);
    Probe(racing, 0);
    racing.Joined();
    interrupt.Live = new[] { B, A };
    Probe(racing, 8000);
    racing.Lost(8040, ConnectionState.Ended);
    Check(racing.Video == B && racing.Candidate == null, "Finish opening B if A ends during the handshake");

    var switched = new Listing { Live = new[] { A } };
    using var alone = new ChannelFollower(() => switched);
    Probe(alone, 0);
    alone.Joined();
    switched.Live = new[] { B, A };
    Probe(alone, 8000);
    alone.Reject(8050, ConnectionState.RateLimited);
    switched.Live = new[] { B };
    Probe(alone, 68050);
    alone.Joined();
    Probe(alone, 76050);
    Check(alone.Video == B && alone.Candidate == null, "A replacement cannot be its own fallback");
  }

  private static void InitialDiscovery()
  {
    var dir = new Listing { Live = new[] { A } };
    using var follower = new ChannelFollower(() => dir);
    Probe(follower, 0);
    follower.Joined();
    for (int now = 2000; now <= 12000; now += 2000)
    {
      follower.Tick(now - 1);
      Check(!follower.Checking, "No extra request between the short startup checks");
      Probe(follower, now);
    }
    follower.Tick(19999);
    Check(!follower.Checking && dir.Calls == 7, "Return to the regular live cadence after startup");
    Probe(follower, 20000);
    Check(follower.Video == A && follower.Candidate == null, "Keep one reader for a stable stream");
  }

  private static void InterruptedContinuation()
  {
    var dir = new Listing { Live = new[] { A } };
    using var follower = new ChannelFollower(() => dir);
    Probe(follower, 0);
    follower.Joined();
    follower.Lost(50, ConnectionState.Interrupted);
    follower.Reject(60, ConnectionState.Forbidden);
    Probe(follower, 1000);
    Check(follower.Video == "" && follower.State == ConnectionState.Switching, "Ignore a detached opening");
    Probe(follower, 3000);
    Check(follower.Video == A, "A repaired cursor can rejoin the same live broadcast");
    follower.Lost(3050, ConnectionState.Interrupted);
    Probe(follower, 4000);
    Probe(follower, 6000);
    Check(follower.Video == "", "Repeated incomplete pages back off even if the directory still says live");
    Probe(follower, 8000);
    Check(follower.Video == A, "Retry the sole stream after the second cooldown");
    follower.Joined();
    follower.Lost(8100, ConnectionState.Ended);
    Probe(follower, 9000);
    Probe(follower, 30000);
    Check(follower.Video == "", "A replay popout is final even if the directory still lists it");
    dir.Live = new[] { B, A };
    Probe(follower, 32000);
    Check(follower.Video == B, "A replacement does not wait for the archived video");
  }

  private static void DelayedChat()
  {
    foreach (var failure in new[] { ConnectionState.Disabled, ConnectionState.WebChanged, ConnectionState.NotFound })
    {
      var dir = new Listing { Live = new[] { A } };
      using var f = new ChannelFollower(() => dir);
      Probe(f, 0);
      f.Joined();
      f.Lost(70, ConnectionState.Ended);
      dir.Live = new[] { B, A };
      Probe(f, 1000);
      Check(f.Video == B, "Select the restart ahead of its archived predecessor");
      f.Lost(1020, failure);
      Probe(f, 2000);
      Check(f.Video == "", "Do not reopen a new chat in a tight loop");
      Probe(f, 4000);
      Check(f.Video == B, "An initially unavailable restart becomes eligible within seconds");
      f.Lost(4020, failure);
      Probe(f, 5000);
      Probe(f, 7000);
      Check(f.Video == "", "The next retry backs off");
      Probe(f, 9000);
      Check(f.Video == B, "Retry after backoff");
      f.Joined();
      f.Lost(9020, ConnectionState.Ended);
      dir.Live = new[] { C, B, A };
      Probe(f, 10000);
      Check(f.Video == C, "An immediately following restart has an independent budget");
    }

    var cached = new Listing { Live = new[] { A, B, C } };
    using var stable = new ChannelFollower(() => cached);
    Probe(stable, 0);
    stable.Joined();
    cached.Live = Array.Empty<string>();
    Probe(stable, 8000);
    cached.Live = new[] { B };
    Probe(stable, 10000);
    Check(stable.Video == A, "An empty list is not a confirmation of a different live stream");
    cached.Live = new[] { C };
    Probe(stable, 12000);
    Check(stable.Video == A, "Two disagreeing results cannot identify a replacement");
    Probe(stable, 14000);
    Check(stable.Video == C, "Two matching alternate results confirm the replacement");
  }

  public static void Run()
  {
    FollowPartTests.Run();
    Selection();
    MultipleStreams();
    ServerPause();
    FailedReplacement();
    InitialDiscovery();
    InterruptedContinuation();
    DelayedChat();
    Console.WriteLine("PASS  Channel follower selection, restarts, service pauses and retries");
  }
}
