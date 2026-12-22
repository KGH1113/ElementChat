using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.Session;
using ElementChat.Tests.Support;
using ElementChat.YouTube.Web;
using static ElementChat.Tests.Support.Asserts;
using static ElementChat.Tests.Support.FollowFixture;

namespace ElementChat.Tests.Session;

// The session following a channel, with a scripted listing and chats.
internal static class FollowSessionTests
{
  private static void RateLimit()
  {
    var chats = new ConcurrentDictionary<string, Stream>();
    var dir = new Listing { Live = new[] { A } };
    var session = TestSessions.Create(() => true, directory: _ => dir, chat: () => new Stream(chats));
    try
    {
      long now = session.NowMs;
      Check(session.Connect("@fixture"), "Connect before chat rate limit");
      Check(
        SpinWait.SpinUntil(
          () =>
          {
            session.Tick(now);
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
            session.Tick(now);
            return session.RetrySeconds == 95;
          },
          3000
        ),
        "HTTP cooldown crosses the poller, mailbox and session"
      );
      dir.Live = new[] { B, A };
      session.Tick(now + 94999);
      session.Retry();
      Check(!session.CanRetry && session.RetrySeconds == 1 && dir.Calls == 1, "Other videos wait too");
      Check(
        SpinWait.SpinUntil(
          () =>
          {
            session.Tick(now + 95000);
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
      session.Dispose();
    }
  }

  private static void SimultaneousLimit()
  {
    var directory = new Listing { Live = new[] { A } };
    var chats = new ConcurrentDictionary<string, Stream>();
    var session = TestSessions.Create(() => true, directory: _ => directory, chat: () => new Stream(chats));
    try
    {
      long now = session.NowMs;
      void Until(Func<bool> ok, string step) =>
        Check(
          SpinWait.SpinUntil(
            () =>
            {
              session.Tick(now);
              return ok();
            },
            3000
          ),
          step
        );
      Check(session.Connect("@fixture"), "Connect both rooms");
      Until(() => chats.ContainsKey(A), "Open primary");
      var a = chats[A];
      a.Deliver("active", intervalMs: 1000);
      Until(() => session.Status == ConnectionState.Live, "Join primary");
      directory.Live = new[] { B, A };
      now += 8000;
      Until(() => chats.ContainsKey(B), "Begin handover");
      var b = chats[B];
      a.Next.SetException(new YouTubeFailure(ConnectionState.RateLimited, 429, 65000));
      b.Page.SetException(new YouTubeFailure(ConnectionState.RateLimited, 429, 120000));
      // Don't pump the session until both workers have published their terminal states.
      Check(SpinWait.SpinUntil(() => a.Closed && b.Closed, 4000), "Both rooms limited before the next frame");
      session.Tick(now);
      session.Tick(now);
      Check(
        session.RetrySeconds == 120 && session.Video == "" && session.Display.Length == 0,
        "Close both rooms and honor the longer retry time"
      );
      directory.Live = new[] { B };
      now += 119999;
      session.Retry();
      session.Tick(now);
      Check(directory.Calls == 2 && session.RetrySeconds == 1, "No early restart across both rooms");
      now++;
      Until(() => chats[B] != b, "Recover after the longer pause");
      chats[B].Deliver("after the pause");
      Until(() => session.Display.Length == 1, "Show the new chat after the service pause");
    }
    finally
    {
      session.Dispose();
    }
  }

  private static void Session()
  {
    var dir = new Listing { Live = new[] { A } };
    var chats = new ConcurrentDictionary<string, Stream>();
    string resolved = null;
    bool placed = true;
    var preferences = new MemoryPreferences();
    ChatSession session = null;
    void Start() =>
      session = TestSessions.Create(
        () => placed,
        preferences,
        path =>
        {
          resolved = path;
          return dir;
        },
        () => new Stream(chats)
      );
    Start();
    long now = session.NowMs;
    void Until(Func<bool> ok, string what)
    {
      Check(
        SpinWait.SpinUntil(
          () =>
          {
            session.Tick(now);
            return ok();
          },
          3000
        ),
        what
      );
    }
    try
    {
      Check(session.Connect("https://youtube.com/@강?si=drop"), "Channel accepted");
      Until(() => chats.ContainsKey(A), "Open A");
      Check(resolved == "@강" && preferences.Channel == "@강|" + Channel, "Keep stable channel, drop query");
      chats[A].Deliver("first");
      Until(() => session.Display.Length == 1, "Show A");
      long start = GC.GetAllocatedBytesForCurrentThread();
      for (int i = 0; i < 250000; i++)
        session.Tick(now);
      long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
      Check(bytes == 0, "Steady connected channel allocated " + bytes);
      dir.Live = new[] { B, A };
      now += 8000;
      Until(() => chats.ContainsKey(B), "Standalone detection while A is still live");
      Check(session.Video == A && session.Display[0].Text == "first", "A is still live while B opens");
      dir.Live = new[] { C, B, A };
      now += 2000;
      Until(() => chats.ContainsKey(C), "Prefer C while B is still connecting");
      chats[C].Deliver("third");
      Until(() => session.Video == C && session.Display.Length == 1, "Show C");
      chats[B].Deliver("late second");
      Until(() => chats[A].Closed && chats[B].Closed, "Dispose old requests");
      Check(session.Display[0].Text == "third" && session.Video == C, "Late B ignored");
      var original = chats[C];
      dir.Live = new[] { "restart-new", C };
      now += 2000;
      Until(() => chats.ContainsKey("restart-new"), "Try a fourth room");
      var denied = chats["restart-new"];
      denied.Page.SetException(new YouTubeFailure(ConnectionState.Disabled));
      Until(() => denied.Closed, "Reject unavailable chat");
      session.Tick(now);
      Check(
        !original.Closed && session.Video == C && session.Display[0].Text == "third",
        "A failed replacement keeps the current chat and its rows"
      );
      now += 2100;
      Until(() => chats["restart-new"] != denied, "Retry even when the listing has not changed");
      chats["restart-new"].Deliver("fourth");
      Until(() => session.Video == "restart-new", "Commit the reopened chat");
      Check(session.Display.Length == 1 && session.Display[0].Text == "fourth", "Swap windows without mixing rows");
      Until(() => original.Closed, "Dispose the previous chat after a successful handover");
      session.Dispose();
      Check(preferences.Channel != "", "Shutdown retains channel");
      dir = new Listing();
      Start();
      now = session.NowMs;
      session.PlacementChanged(false);
      session.Tick(now);
      Check(!session.Active && dir.Calls == 0, "No enabled placement, no request");
      session.PlacementChanged(true);
      Until(() => session.Status == ConnectionState.Waiting, "Restore after restart");
      Check(resolved == "channel/" + Channel, "Resolve pinned ID on restart");
      placed = false;
      now += 5500;
      session.Tick(now);
      Check(!session.Active && preferences.Channel != "", "Pause on profile with no HUD");
      placed = true;
      dir = new Listing { Live = new[] { A } };
      chats.Clear();
      session.PlacementChanged(true);
      Until(() => chats.ContainsKey(A), "Resume saved channel on profile activation");
      chats[A].Deliver("end", true);
      Until(() => session.Status == ConnectionState.Retrying, "Check a first page with no continuation");
      Check(session.Display.Length == 0, "A stale room cannot seed the overlay or replay during confirmation");
      Until(() => session.Status == ConnectionState.Switching, "Ended clears display");
      Check(session.Display.Length == 0 && session.Active, "Wait on channel after ending");
      var interrupted = chats[A];
      now += 3000;
      Until(() => chats[A] != interrupted, "Reopen a repaired room without a two-minute delay");
      chats[A].Deliver("same broadcast");
      Until(() => session.Display.Length == 1, "A live continuation confirms the room");
      Check(session.Display[0].Text == "same broadcast", "Do not mix unconfirmed history into the new room");
      dir.Live = new[] { B, A };
      now += 2000;
      Until(() => chats.ContainsKey(B), "Seek a replacement on the next fast check");
      Check(session.Video == A && session.Display[0].Text == "same broadcast", "Keep A while B opens");
      chats[B].Deliver("rebroadcast");
      Until(() => session.Video == B && session.Display.Length == 1, "Rebroadcast");
      Check(session.Display[0].Text == "rebroadcast", "Show the replacement chat exactly once");
      placed = false;
      session.PlacementChanged(false);
      for (int i = 0; i < 100; i++)
      {
        _ = session.Display;
        session.Tick(now += 100);
      }
      Check(
        !session.Active && session.Display.Length == 0 && preferences.Channel != "",
        "A preview still reading Display cannot keep an applied removal alive"
      );
      placed = true;
      session.PlacementChanged(true);
      Until(() => session.Active, "Restore on enabled placement");
      session.Disconnect();
      Check(
        !session.Active && preferences.Channel == "" && session.Display.Length == 0,
        "Forget on explicit disconnect"
      );
      session.PlacementChanged(true);
      session.Tick(now + 60000);
      Check(!session.Active, "Explicit disconnect sticks");

      var slow = dir = new Listing
      {
        Gate = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously),
      };
      Check(session.Connect("@slow"), "Slow channel");
      Check(SpinWait.SpinUntil(() => Volatile.Read(ref slow.Calls) > 0, 3000), "Pending lookup");
      session.Disconnect();
      dir = new Listing();
      Check(session.Connect("@fresh"), "New channel");
      slow.Gate.SetResult(new[] { C });
      Until(() => slow.Closed && session.Status == ConnectionState.Waiting, "Cancelled lookup cannot take over");
      Check(session.Video == "" && session.Source == "@fresh", "Old channel ignored");
      session.Disconnect();
      chats.Clear();
      Check(session.Connect(A), "Start a direct, one-off broadcast");
      Until(() => chats.ContainsKey(A), "Direct broadcast opened");
      chats[A].Deliver("last", true);
      Until(() => session.Display.Length == 1, "Retain rows while checking a missing cursor");
      Until(() => session.Status == ConnectionState.Ended, "Confirm a one-off broadcast ended");
      Check(
        !session.Active && session.Display.Length == 0 && session.Video == "" && preferences.Channel == "",
        "Ended direct chat cannot become the snapshot for a later run"
      );
    }
    finally
    {
      session.Dispose();
    }
  }

  public static void Run()
  {
    RateLimit();
    SimultaneousLimit();
    Session();
    Console.WriteLine(
      "PASS  Stream handover A/B/C, stale responses, rate limits, restart, profiles, opt-out, 250000 frames without allocations"
    );
  }
}
