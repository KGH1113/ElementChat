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
  }

  private static void BurstIdentityAndModeration()
  {
    var api = new Api();
    var items = new YouTubeItem[20];
    var lines = new ChatLine[20];
    for (int i = 0; i < items.Length; i++)
    {
      lines[i] = new ChatLine { Text = i.ToString() };
      items[i] = Line(i.ToString(), i == 18 || i == 19 ? "banned" : "other", lines[i]);
    }
    api.Results.Enqueue(Page("first", 0, items));
    api.Results.Enqueue(Page("second", 1500, Line("19", "banned", new ChatLine())));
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
      snapshots[0].Length == 10
        && ReferenceEquals(snapshots[0][0], lines[10])
        && ReferenceEquals(snapshots[0][9], lines[19]),
      "Burst must retain the newest ten in order"
    );
    Check(
      snapshots[1].Length == 7
        && ReferenceEquals(snapshots[1][0], lines[11])
        && ReferenceEquals(snapshots[1][6], lines[17]),
      "Moderation or identity failed"
    );
    Check(snapshots[0].Length == 10 && ReferenceEquals(snapshots[0][0], lines[10]), "Published snapshot was mutated");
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
    for (int i = 0; i < 10; i++)
      Check(snapshots[64][i].Text == (8183 + i).ToString(), "Wrong visible order after history turnover");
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
