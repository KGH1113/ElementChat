using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.Tests.Support;
using ElementChat.YouTube.LiveChat;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Session;

internal static class ChatSessionTests
{
  private sealed class LiveApi : IYouTubeApi
  {
    public readonly ManualResetEventSlim Disposed = new();

    public Task<string> ResolveAsync(string videoId, CancellationToken cancel) => Task.FromResult("test");

    public Task<YouTubePage> ReadAsync(string chatId, string pageToken, CancellationToken cancel) =>
      Task.FromResult(
        new YouTubePage
        {
          NextToken = "more",
          Items = new[]
          {
            new YouTubeItem
            {
              Id = "1",
              Line = new ChatLine { Text = "hello" },
            },
          },
        }
      );

    public void Dispose() => Disposed.Set();
  }

  public static void Run()
  {
    var api = new LiveApi();
    bool placed = true;
    var preferences = new MemoryPreferences();
    var session = TestSessions.Create(preferences: preferences);
    session.Record = false;
    session.Dispose();
    Check(!preferences.SaveChatInReplays, "Remember opt-out");
    session = TestSessions.Create(() => placed, preferences);
    try
    {
      Check(!session.Record, "Opt-out survives a new session");
      session.Record = true;
      Check(preferences.SaveChatInReplays, "Remember re-enabling recording");
      Check(!session.Connect("invalid"), "reject before request");
      session.Begin("a_b-Cd12x3Z", () => api);
      Check(
        SpinWait.SpinUntil(
          () =>
          {
            session.Tick();
            return session.Status == ConnectionState.Live && session.Display.Length == 1;
          },
          3000
        ),
        "receive on the game thread"
      );
      var live = session.Display;
      Check(live[0].Text == "hello" && live[0].ArrivedMs > 0, "stamp on delivery");
      for (int i = 0; i < 5000; i++)
        session.Tick();
      const int count = 250000;
      long start = Stopwatch.GetTimestamp();
      long before = GC.GetAllocatedBytesForCurrentThread();
      for (int i = 0; i < count; i++)
      {
        session.Tick();
        if (!ReferenceEquals(live, session.Display))
          throw new Exception("Changed without messages");
      }
      long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
      double ns = (Stopwatch.GetTimestamp() - start) * (1e9 / Stopwatch.Frequency / count);
      Console.WriteLine(
        $"Game-thread update + snapshot read ({RuntimeInformation.FrameworkDescription}, {count:N0} steady frames): {bytes} B total, {ns:F1} ns/frame"
      );
      Check(bytes == 0, "game-thread allocations");
      long now = session.NowMs;
      session.Tick(now + 6000);
      Check(session.Active, "HUD hidden with an applied element must keep recording");
      placed = false;
      session.Tick(now + 9000);
      Check(session.Active, "allow editor transition");
      session.Tick(now + 12000);
      Check(session.Display.Length == 0 && !session.Active, "Remove last element, stop polling and clear");
      Check(api.Disposed.Wait(3000), "cancellation disposes transport");
    }
    finally
    {
      session.Dispose();
    }
  }
}
