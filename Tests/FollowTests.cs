using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using static ElementChat.Tests.Program;

namespace ElementChat.Tests;

internal static class FollowTests
{
  const string A = "stream-aaaa",
    B = "stream-bbbb",
    C = "stream-cccc";

  sealed class Listing : IChannelDirectory
  {
    public string ChannelId => DirectoryTests.Channel;
    internal volatile string[] Live = Array.Empty<string>();
    internal volatile ConnectionState Error;
    internal int RetryAfterMs;
    internal volatile bool Closed;
    internal TaskCompletionSource<string[]> Gate;
    internal int Calls;

    public Task<string[]> LiveAsync(CancellationToken cancel)
    {
      Interlocked.Increment(ref Calls);
      if (Error != ConnectionState.Idle)
        throw new YouTubeFailure(Error, retryAfterMs: RetryAfterMs);
      return Gate?.Task ?? Task.FromResult(Live);
    }

    public void Dispose() => Closed = true;
  }

  static void Probe(ChannelFollower f, long now)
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

  static void Selection()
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

  static void MultipleStreams()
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

  static void ServerPause()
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

    var chats = new ConcurrentDictionary<string, Stream>();
    var dir = new Listing { Live = new[] { A } };
    ChatSession.Start(Console.WriteLine, () => true, directory: _ => dir, chat: () => new Stream(chats));
    try
    {
      long now = ChatSession.NowMs;
      Check(ChatSession.Connect("@fixture"), "Connect before chat rate limit");
      Check(
        SpinWait.SpinUntil(
          () =>
          {
            ChatSession.Update(now);
            return chats.ContainsKey(A);
          },
          3000
        ),
        "Request A"
      );
      chats[A].Page.SetException(new YouTubeFailure(ConnectionState.RateLimited, 429, 95000));
      Check(
        SpinWait.SpinUntil(
          () =>
          {
            ChatSession.Update(now);
            return ChatSession.RetrySeconds == 95;
          },
          3000
        ),
        "HTTP cooldown crosses the poller, mailbox and session"
      );
      dir.Live = new[] { B, A };
      ChatSession.Update(now + 94999);
      ChatSession.Retry();
      Check(!ChatSession.CanRetry && ChatSession.RetrySeconds == 1 && dir.Calls == 1, "Other videos wait too");
      Check(
        SpinWait.SpinUntil(
          () =>
          {
            ChatSession.Update(now + 95000);
            return chats.ContainsKey(B);
          },
          3000
        ),
        "Discover a replacement after the cooldown"
      );
      chats[B].Deliver("new");
    }
    finally
    {
      ChatSession.Stop();
    }
  }

  static void FailedReplacement()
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

  static void SimultaneousLimit()
  {
    var directory = new Listing { Live = new[] { A } };
    var chats = new ConcurrentDictionary<string, Stream>();
    ChatSession.Start(Console.WriteLine, () => true, directory: _ => directory, chat: () => new Stream(chats));
    try
    {
      long now = ChatSession.NowMs;
      void Until(Func<bool> ok, string step) =>
        Check(
          SpinWait.SpinUntil(
            () =>
            {
              ChatSession.Update(now);
              return ok();
            },
            3000
          ),
          step
        );
      Check(ChatSession.Connect("@fixture"), "Connect both rooms");
      Until(() => chats.ContainsKey(A), "Open primary");
      var a = chats[A];
      a.Deliver("active", intervalMs: 1000);
      Until(() => ChatSession.Status == ConnectionState.Live, "Join primary");
      directory.Live = new[] { B, A };
      now += 8000;
      Until(() => chats.ContainsKey(B), "Begin handover");
      var b = chats[B];
      a.Next.SetException(new YouTubeFailure(ConnectionState.RateLimited, 429, 65000));
      b.Page.SetException(new YouTubeFailure(ConnectionState.RateLimited, 429, 120000));
      // Don't pump the session until both workers have published their terminal states.
      Check(SpinWait.SpinUntil(() => a.Closed && b.Closed, 4000), "Both rooms limited before the next frame");
      ChatSession.Update(now);
      ChatSession.Update(now);
      Check(
        ChatSession.RetrySeconds == 120 && ChatSession.Video == "" && ChatSession.Display.Length == 0,
        "Close both rooms and honor the longer retry time"
      );
      directory.Live = new[] { B };
      now += 119999;
      ChatSession.Retry();
      ChatSession.Update(now);
      Check(directory.Calls == 2 && ChatSession.RetrySeconds == 1, "No early restart across both rooms");
      now++;
      Until(() => chats[B] != b, "Recover after the longer pause");
      chats[B].Deliver("after the pause");
      Until(() => ChatSession.Display.Length == 1, "Show the new chat after the service pause");
    }
    finally
    {
      ChatSession.Stop();
    }
  }

  static void InitialDiscovery()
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

  static void InterruptedContinuation()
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

  static void DelayedChat()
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

  sealed class Stream : IYouTubeApi
  {
    readonly ConcurrentDictionary<string, Stream> byId;
    public readonly TaskCompletionSource<YouTubePage> Page = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public readonly TaskCompletionSource<YouTubePage> Next = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public volatile bool Closed;

    public Stream(ConcurrentDictionary<string, Stream> byId) => this.byId = byId;

    public Task<string> ResolveAsync(string video, CancellationToken cancel)
    {
      byId[video] = this;
      return Task.FromResult(video);
    }

    public Task<YouTubePage> ReadAsync(string chat, string token, CancellationToken cancel) =>
      string.IsNullOrEmpty(token) ? Page.Task : Next.Task;

    public void Dispose() => Closed = true;

    internal void Deliver(string message, bool ended = false, int intervalMs = 60000) =>
      Page.SetResult(
        new YouTubePage
        {
          Items = new[]
          {
            new YouTubeItem
            {
              Id = "same-id",
              Line = new ChatLine { Name = "Sora", Text = message },
            },
          },
          NextToken = ended ? "" : "next",
          IntervalMs = intervalMs,
        }
      );
  }

  static void Session()
  {
    var dir = new Listing { Live = new[] { A } };
    var chats = new ConcurrentDictionary<string, Stream>();
    string preference = "",
      resolved = null;
    bool placed = true;
    void Start() =>
      ChatSession.Start(
        Console.WriteLine,
        () => placed,
        savedChannel: preference,
        rememberChannel: x => preference = x,
        directory: path =>
        {
          resolved = path;
          return dir;
        },
        chat: () => new Stream(chats)
      );
    Start();
    long now = ChatSession.NowMs;
    void Until(Func<bool> ok, string what)
    {
      Check(
        SpinWait.SpinUntil(
          () =>
          {
            ChatSession.Update(now);
            return ok();
          },
          3000
        ),
        what
      );
    }
    try
    {
      Check(ChatSession.Connect("https://youtube.com/@강?si=drop"), "Channel accepted");
      Until(() => chats.ContainsKey(A), "Open A");
      Check(resolved == "@강" && preference == "@강|" + DirectoryTests.Channel, "Keep stable channel, drop query");
      chats[A].Deliver("first");
      Until(() => ChatSession.Display.Length == 1, "Show A");
      long start = GC.GetAllocatedBytesForCurrentThread();
      for (int i = 0; i < 250000; i++)
        ChatSession.Update(now);
      long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
      Check(bytes == 0, "Steady connected channel allocated " + bytes);
      dir.Live = new[] { B, A };
      now += 8000;
      Until(() => chats.ContainsKey(B), "Standalone detection while A is still live");
      Check(ChatSession.Video == A && ChatSession.Display[0].Text == "first", "A is still live while B opens");
      dir.Live = new[] { C, B, A };
      now += 2000;
      Until(() => chats.ContainsKey(C), "Prefer C while B is still connecting");
      chats[C].Deliver("third");
      Until(() => ChatSession.Video == C && ChatSession.Display.Length == 1, "Show C");
      chats[B].Deliver("late second");
      Until(() => chats[A].Closed && chats[B].Closed, "Dispose old requests");
      Check(ChatSession.Display[0].Text == "third" && ChatSession.Video == C, "Late B ignored");
      var original = chats[C];
      dir.Live = new[] { "restart-new", C };
      now += 2000;
      Until(() => chats.ContainsKey("restart-new"), "Try a fourth room");
      var denied = chats["restart-new"];
      denied.Page.SetException(new YouTubeFailure(ConnectionState.Disabled));
      Until(() => denied.Closed, "Reject unavailable chat");
      ChatSession.Update(now);
      Check(
        !original.Closed && ChatSession.Video == C && ChatSession.Display[0].Text == "third",
        "A failed replacement keeps the current chat and its rows"
      );
      now += 2100;
      Until(() => chats["restart-new"] != denied, "Retry even when the listing has not changed");
      chats["restart-new"].Deliver("fourth");
      Until(() => ChatSession.Video == "restart-new", "Commit the reopened chat");
      Check(
        ChatSession.Display.Length == 1 && ChatSession.Display[0].Text == "fourth",
        "Swap windows without mixing rows"
      );
      Until(() => original.Closed, "Dispose the previous chat after a successful handover");
      ChatSession.Stop();
      Check(preference != "", "Shutdown retains channel");
      dir = new Listing();
      Start();
      now = ChatSession.NowMs;
      ChatSession.PlacementChanged(false);
      ChatSession.Update(now);
      Check(!ChatSession.Active && dir.Calls == 0, "No enabled placement, no request");
      ChatSession.PlacementChanged(true);
      Until(() => ChatSession.Status == ConnectionState.Waiting, "Restore after restart");
      Check(resolved == "channel/" + DirectoryTests.Channel, "Resolve pinned ID on restart");
      placed = false;
      now += 5500;
      ChatSession.Update(now);
      Check(!ChatSession.Active && preference != "", "Pause on profile with no HUD");
      placed = true;
      dir = new Listing { Live = new[] { A } };
      chats.Clear();
      ChatSession.PlacementChanged(true);
      Until(() => chats.ContainsKey(A), "Resume saved channel on profile activation");
      chats[A].Deliver("end", true);
      Until(() => ChatSession.Status == ConnectionState.Retrying, "Check a first page with no continuation");
      Check(ChatSession.Display.Length == 0, "A stale room cannot seed the overlay or replay during confirmation");
      Until(() => ChatSession.Status == ConnectionState.Switching, "Ended clears display");
      Check(ChatSession.Display.Length == 0 && ChatSession.Active, "Wait on channel after ending");
      var interrupted = chats[A];
      now += 3000;
      Until(() => chats[A] != interrupted, "Reopen a repaired room without a two-minute delay");
      chats[A].Deliver("same broadcast");
      Until(() => ChatSession.Display.Length == 1, "A live continuation confirms the room");
      Check(ChatSession.Display[0].Text == "same broadcast", "Do not mix unconfirmed history into the new room");
      dir.Live = new[] { B, A };
      now += 2000;
      Until(() => chats.ContainsKey(B), "Seek a replacement on the next fast check");
      Check(ChatSession.Video == A && ChatSession.Display[0].Text == "same broadcast", "Keep A while B opens");
      chats[B].Deliver("rebroadcast");
      Until(() => ChatSession.Video == B && ChatSession.Display.Length == 1, "Rebroadcast");
      Check(ChatSession.Display[0].Text == "rebroadcast", "Show the replacement chat exactly once");
      placed = false;
      ChatSession.PlacementChanged(false);
      for (int i = 0; i < 100; i++)
      {
        _ = ChatSession.Display;
        ChatSession.Update(now += 100);
      }
      Check(
        !ChatSession.Active && ChatSession.Display.Length == 0 && preference != "",
        "A preview still reading Display cannot keep an applied removal alive"
      );
      placed = true;
      ChatSession.PlacementChanged(true);
      Until(() => ChatSession.Active, "Restore on enabled placement");
      ChatSession.Disconnect();
      Check(
        !ChatSession.Active && preference == "" && ChatSession.Display.Length == 0,
        "Forget on explicit disconnect"
      );
      ChatSession.PlacementChanged(true);
      ChatSession.Update(now + 60000);
      Check(!ChatSession.Active, "Explicit disconnect sticks");

      var slow = dir = new Listing
      {
        Gate = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously),
      };
      Check(ChatSession.Connect("@slow"), "Slow channel");
      Check(SpinWait.SpinUntil(() => Volatile.Read(ref slow.Calls) > 0, 3000), "Pending lookup");
      ChatSession.Disconnect();
      dir = new Listing();
      Check(ChatSession.Connect("@fresh"), "New channel");
      slow.Gate.SetResult(new[] { C });
      Until(() => slow.Closed && ChatSession.Status == ConnectionState.Waiting, "Cancelled lookup cannot take over");
      Check(ChatSession.Video == "" && ChatSession.Source == "@fresh", "Old channel ignored");
      ChatSession.Disconnect();
      chats.Clear();
      Check(ChatSession.Connect(A), "Start a direct, one-off broadcast");
      Until(() => chats.ContainsKey(A), "Direct broadcast opened");
      chats[A].Deliver("last", true);
      Until(() => ChatSession.Display.Length == 1, "Retain rows while checking a missing cursor");
      Until(() => ChatSession.Status == ConnectionState.Ended, "Confirm a one-off broadcast ended");
      Check(
        !ChatSession.Active && ChatSession.Display.Length == 0 && ChatSession.Video == "" && preference == "",
        "Ended direct chat cannot become the snapshot for a later run"
      );
    }
    finally
    {
      ChatSession.Stop();
    }
  }

  internal static void Run()
  {
    Selection();
    MultipleStreams();
    ServerPause();
    FailedReplacement();
    SimultaneousLimit();
    InitialDiscovery();
    InterruptedContinuation();
    DelayedChat();
    Session();
    Console.WriteLine(
      "PASS  Stream handover A/B/C, stale responses, rate limits, restart, profiles, opt-out, 250000 frames without allocations"
    );
  }
}
