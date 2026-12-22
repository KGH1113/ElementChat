using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.YouTube.LiveChat;
using ElementChat.YouTube.Web;

namespace ElementChat.Tests.YouTube;

internal static class PollerTests
{
  private sealed class Api : IYouTubeApi
  {
    public readonly Queue<object> Results = new Queue<object>();
    public readonly List<string> Tokens = new List<string>();
    public int Resolves;

    public Task<string> ResolveAsync(string videoId, CancellationToken cancel)
    {
      Resolves++;
      return Task.FromResult("chat");
    }

    public Task<YouTubePage> ReadAsync(string chatId, string pageToken, CancellationToken cancel)
    {
      Tokens.Add(pageToken);
      object result = Results.Dequeue();
      if (result is ConnectionState failure)
        throw new YouTubeFailure(failure);
      return Task.FromResult((YouTubePage)result);
    }

    public void Dispose() { }
  }

  private static void Check(bool condition, string message)
  {
    if (!condition)
      throw new Exception(message);
  }

  private static YouTubeItem Line(string id, string author, ChatLine line) =>
    new YouTubeItem
    {
      Id = id,
      AuthorId = author,
      Line = line,
    };

  private static YouTubePage Page(string token, int interval, params YouTubeItem[] items) =>
    new YouTubePage
    {
      NextToken = token,
      IntervalMs = interval,
      Items = items,
    };

  private static void RunPoller(Api api, List<ChatLine[]> snapshots, List<ConnectionState> states, List<int> delays)
  {
    var poller = new ChatPoller(
      api,
      snapshots.Add,
      states.Add,
      (ms, token) =>
      {
        delays.Add(ms);
        return Task.CompletedTask;
      }
    );
    poller.RunAsync("video", CancellationToken.None).GetAwaiter().GetResult();
  }

  public static void Run()
  {
    BurstIdentityAndModeration();
    LongHistory();
    RetryAndTokenRetention();
    RecoverCursor();
    TerminalAndRetryLimit();
    Cancellation();
    WindowSnapshots();
    BoundedIds();
    CursorRestartsOnce();
    BackoffLimit();
    SourceOwnsPushState();
  }

  private static void WindowSnapshots()
  {
    var window = new MessageWindow();
    Check(window.TakeSnapshot() == null, "An untouched window has nothing to publish");
    window.Apply(Line("1", "a", new ChatLine()));
    window.Apply(new YouTubeItem { DeletedId = "1" });
    Check(window.TakeSnapshot() == null, "A row added and retracted at once is no change");
    var line = new ChatLine();
    window.Apply(Line("2", "a", line));
    var shown = window.TakeSnapshot();
    Check(shown.Length == 1 && shown[0] == line && window.TakeSnapshot() == null, "Publish a change once");
    window.Apply(new YouTubeItem { BannedAuthorId = "a" });
    Check(window.TakeSnapshot().Length == 0 && shown[0] == line, "A ban empties the window, not old snapshots");
    window.Apply(Line("2", "a", new ChatLine()));
    Check(window.TakeSnapshot() == null, "A banned row stays remembered");
  }

  private static void BoundedIds()
  {
    var ids = new RecentIds();
    Check(!ids.Add(null) && !ids.Add("") && ids.Add("0") && !ids.Add("0"), "Remember each real id once");
    for (int i = 1; i < RecentIds.Limit - 1; i++)
      ids.Add(i.ToString());
    Check(!ids.Full && ids.Add("last") && ids.Full && !ids.Add("0"), "Fill the history");
    Check(ids.Add("over") && ids.Add("0") && !ids.Add("last"), "Forget the oldest id first");
  }

  private static void CursorRestartsOnce()
  {
    var cursor = new ChatCursor { ChatId = "chat" };
    cursor.Advance("next");
    Check(cursor.TryRestart() && cursor.ChatId == null && cursor.Token == null, "A restart asks the popout again");
    Check(!cursor.TryRestart(), "Only one restart without progress");
    cursor.Confirm();
    Check(cursor.TryRestart(), "Progress allows another restart");
  }

  private static void BackoffLimit()
  {
    var backoff = new NetworkBackoff();
    foreach (int expected in new[] { 1000, 2000, 4000, 8000, 16000 })
      Check(backoff.TryNext(out int ms) && ms == expected, "Pauses double");
    Check(!backoff.TryNext(out _), "Give up on the sixth failure");
    backoff.Reset();
    Check(backoff.TryNext(out int first) && first == 1000, "Success starts over");
  }

  private sealed class Notified : IYouTubeApi
  {
    public bool PushReady => true;
    public int Wakeups => 3;

    public Task<string> ResolveAsync(string videoId, CancellationToken cancel) =>
      throw new YouTubeFailure(ConnectionState.Disabled);

    public Task<YouTubePage> ReadAsync(string chatId, string pageToken, CancellationToken cancel) =>
      throw new NotSupportedException();

    public void Dispose() { }
  }

  private static void SourceOwnsPushState()
  {
    var connection = new ChatConnection("video", () => new Notified());
    connection.Completion.GetAwaiter().GetResult();
    Check(
      connection.PushReady && connection.Wakeups == 3 && connection.State == ConnectionState.Disabled,
      "A connection asks its source about push"
    );
  }

  private static void BurstIdentityAndModeration()
  {
    var api = new Api();
    // Ten more than are kept, so the first kept is the eleventh.
    const int kept = ChatLine.Capacity,
      count = kept + 10;
    var items = new YouTubeItem[count];
    var lines = new ChatLine[count];
    for (int i = 0; i < items.Length; i++)
    {
      lines[i] = new ChatLine { Text = i.ToString() };
      items[i] = Line(i.ToString(), i >= count - 2 ? "banned" : "other", lines[i]);
    }
    api.Results.Enqueue(Page("first", 0, items));
    api.Results.Enqueue(Page("second", 1500, Line((count - 1).ToString(), "banned", new ChatLine())));
    api.Results.Enqueue(
      Page(
        "third",
        2000,
        new YouTubeItem { DeletedId = "10" },
        new YouTubeItem { DeletedId = "late" },
        new YouTubeItem { BannedAuthorId = "banned" }
      )
    );
    api.Results.Enqueue(
      Page(
        "done",
        1000,
        Line("late", "x", new ChatLine()),
        Line("temporary", "x", new ChatLine()),
        new YouTubeItem { DeletedId = "temporary" }
      )
    );
    api.Results.Enqueue(ConnectionState.Ended);
    var snapshots = new List<ChatLine[]>();
    var states = new List<ConnectionState>();
    var delays = new List<int>();
    RunPoller(api, snapshots, states, delays);
    Check(snapshots.Count == 2, "Unchanged windows must not be published");
    Check(
      snapshots[0].Length == kept
        && ReferenceEquals(snapshots[0][0], lines[10])
        && ReferenceEquals(snapshots[0][kept - 1], lines[count - 1]),
      "Burst must retain the newest in order"
    );
    Check(
      snapshots[1].Length == kept - 3
        && ReferenceEquals(snapshots[1][0], lines[11])
        && ReferenceEquals(snapshots[1][kept - 4], lines[count - 3]),
      "Moderation or identity failed"
    );
    Check(snapshots[0].Length == kept && ReferenceEquals(snapshots[0][0], lines[10]), "Published snapshot was mutated");
    Check(
      delays.Count == 4 && delays[0] == 1000 && delays[1] == 1500 && delays[2] == 2000 && delays[3] == 1000,
      "Polling intervals failed"
    );
    Check(states[states.Count - 1] == ConnectionState.Ended, "Ended state missing");
  }

  private static void LongHistory()
  {
    // Repeated page overlap and a repaired cursor must not replay visible rows,
    // even after the bounded history has wrapped around.
    var api = new Api();
    for (int batch = 0; batch < 64; batch++)
    {
      var page = new YouTubeItem[128];
      for (int i = 0; i < page.Length; i++)
      {
        string id = (batch * 128 + i).ToString();
        page[i] = Line(id, "viewer", new ChatLine { Text = id });
      }
      api.Results.Enqueue(Page("fresh", 1000, page));
      api.Results.Enqueue(Page("overlap", 1000, page));
    }
    api.Results.Enqueue(Page("recent", 1000, Line("4096", "viewer", new ChatLine())));
    // Moderation events also consume history entries without advancing the feed.
    for (int batch = 0; batch < 32; batch++)
    {
      var removals = new YouTubeItem[128];
      for (int i = 0; i < removals.Length; i++)
        removals[i] = new YouTubeItem { DeletedId = "old-" + (batch * 128 + i) };
      api.Results.Enqueue(Page("deletions", 1000, removals));
    }
    api.Results.Enqueue(Page("", 1000));
    api.Results.Enqueue(
      Page(
        "recovered",
        1000,
        Line("8182", "viewer", new ChatLine { Text = "stale" }),
        Line("8191", "viewer", new ChatLine { Text = "stale" }),
        Line("old-4095", "viewer", new ChatLine { Text = "deleted" })
      )
    );
    api.Results.Enqueue(Page("new", 1000, Line("8192", "viewer", new ChatLine { Text = "8192" })));
    api.Results.Enqueue(ConnectionState.Ended);
    var snapshots = new List<ChatLine[]>();
    RunPoller(api, snapshots, new List<ConnectionState>(), new List<int>());
    Check(api.Resolves == 2 && snapshots.Count == 65, "A long session replayed overlapping or retained messages");
    for (int i = 0; i < ChatLine.Capacity; i++)
      Check(snapshots[64][i].Text == (8193 - ChatLine.Capacity + i).ToString(), "Wrong visible order after history turnover");
  }

  private static void RetryAndTokenRetention()
  {
    var api = new Api();
    api.Results.Enqueue(Page("next", 1000));
    api.Results.Enqueue(ConnectionState.NetworkError);
    api.Results.Enqueue(ConnectionState.NetworkError);
    api.Results.Enqueue(Page("later", 1000));
    api.Results.Enqueue(ConnectionState.NetworkError);
    api.Results.Enqueue(ConnectionState.Ended);
    var snapshots = new List<ChatLine[]>();
    var states = new List<ConnectionState>();
    var delays = new List<int>();
    RunPoller(api, snapshots, states, delays);
    Check(
      api.Resolves == 1
        && api.Tokens.Count == 6
        && api.Tokens[0] == null
        && api.Tokens[1] == "next"
        && api.Tokens[2] == "next"
        && api.Tokens[3] == "next"
        && api.Tokens[4] == "later"
        && api.Tokens[5] == "later",
      "Token changed across retry"
    );
    Check(
      delays.Count == 5
        && delays[0] == 1000
        && delays[1] == 1000
        && delays[2] == 2000
        && delays[3] == 1000
        && delays[4] == 1000,
      "Backoff did not increase and reset"
    );
    Check(snapshots.Count == 0 && states[states.Count - 1] == ConnectionState.Ended, "Unexpected retry result");
  }

  private static void RecoverCursor()
  {
    foreach (object interrupted in new object[] { Page("", 5000), ConnectionState.WebChanged })
    {
      var api = new Api();
      var first = new ChatLine { Text = "before" };
      var next = new ChatLine { Text = "after" };
      api.Results.Enqueue(Page("old", 1400, Line("1", "a", first)));
      api.Results.Enqueue(interrupted);
      api.Results.Enqueue(Page("new", 1600, Line("1", "a", new ChatLine()), Line("2", "b", next)));
      api.Results.Enqueue(ConnectionState.Ended);
      var snapshots = new List<ChatLine[]>();
      var states = new List<ConnectionState>();
      var delays = new List<int>();
      RunPoller(api, snapshots, states, delays);
      Check(api.Resolves == 2 && api.Tokens[2] == null && api.Tokens[3] == "new", "Refresh the stale page once");
      Check(
        snapshots.Count == 2 && snapshots[1].Length == 2 && snapshots[1][0] == first && snapshots[1][1] == next,
        "A refresh does not clear or duplicate existing chat"
      );
      Check(
        delays.Count == 3
          && delays[1] == 1000
          && states.Contains(ConnectionState.Retrying)
          && states[^2] == ConnectionState.Live
          && states[^1] == ConnectionState.Ended,
        "Recover after one interruption"
      );
    }
    var stopped = new Api();
    stopped.Results.Enqueue(Page("", 5000));
    stopped.Results.Enqueue(Page("", 5000));
    var stopStates = new List<ConnectionState>();
    RunPoller(stopped, new List<ChatLine[]>(), stopStates, new List<int>());
    Check(
      stopped.Resolves == 2 && stopStates[^1] == ConnectionState.Interrupted,
      "A fresh chat with no continuation is distinct from an explicit replay popout"
    );
  }

  private static void TerminalAndRetryLimit()
  {
    var api = new Api();
    api.Results.Enqueue(ConnectionState.Forbidden);
    var states = new List<ConnectionState>();
    var delays = new List<int>();
    RunPoller(api, new List<ChatLine[]>(), states, delays);
    Check(
      api.Tokens.Count == 1 && delays.Count == 0 && states[states.Count - 1] == ConnectionState.Forbidden,
      "Terminal failure did not stop"
    );

    api = new Api();
    for (int i = 0; i < 6; i++)
      api.Results.Enqueue(ConnectionState.NetworkError);
    states = new List<ConnectionState>();
    delays = new List<int>();
    RunPoller(api, new List<ChatLine[]>(), states, delays);
    Check(
      api.Tokens.Count == 6
        && delays.Count == 5
        && delays[4] == 16000
        && states[states.Count - 1] == ConnectionState.NetworkError,
      "Network failure limit failed"
    );
  }

  private static void Cancellation()
  {
    var api = new Api();
    api.Results.Enqueue(Page("next", 1000));
    using (var cancel = new CancellationTokenSource())
    {
      var poller = new ChatPoller(
        api,
        _ => throw new Exception("Unexpected snapshot"),
        _ => { },
        (ms, token) =>
        {
          cancel.Cancel();
          return Task.FromCanceled(token);
        }
      );
      poller.RunAsync("video", cancel.Token).GetAwaiter().GetResult();
      Check(api.Tokens.Count == 1, "Cancellation did not stop polling");
    }
  }
}
