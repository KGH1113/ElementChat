using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.LiveChat;

internal sealed class ChatPoller
{
  private const int SeenLimit = 4096;
  internal int RetryAfterMs { get; private set; }
  private readonly IYouTubeApi api;
  private readonly Action<ChatLine[]> publish;
  private readonly Action<ConnectionState> status;
  private readonly Func<int, CancellationToken, Task> delay;

  public ChatPoller(IYouTubeApi api, Action<ChatLine[]> publish, Action<ConnectionState> status)
    : this(api, publish, status, (ms, token) => Task.Delay(ms, token)) { }

  internal ChatPoller(
    IYouTubeApi api,
    Action<ChatLine[]> publish,
    Action<ConnectionState> status,
    Func<int, CancellationToken, Task> delay
  )
  {
    this.api = api;
    this.publish = publish;
    this.status = status;
    this.delay = delay;
  }

  public async Task RunAsync(string videoId, CancellationToken cancel)
  {
    var window = new List<(string Id, string Author, ChatLine Line)>(ChatLine.Capacity + 1);
    var seen = new HashSet<string>();
    var order = new Queue<string>();
    bool Remember(string id)
    {
      if (string.IsNullOrEmpty(id) || !seen.Add(id))
        return false;
      if (order.Count == SeenLimit)
        seen.Remove(order.Dequeue());
      order.Enqueue(id);
      // A run of deletions can age a still-visible ID out of the history.
      // Check at most ten rows when a repaired cursor serves it again.
      if (order.Count == SeenLimit)
        for (int i = 0; i < window.Count; i++)
          if (window[i].Id == id)
            return false;
      return true;
    }
    string chatId = null,
      token = null;
    int backoff = 1000;
    int failures = 0;
    bool refreshing = false;
    ChatLine[] lastSnapshot = Array.Empty<ChatLine>();
    status(ConnectionState.Connecting);
    try
    {
      while (true)
      {
        cancel.ThrowIfCancellationRequested();
        try
        {
          if (chatId == null)
            chatId = await api.ResolveAsync(videoId, cancel).ConfigureAwait(false);
          var page = await api.ReadAsync(chatId, token, cancel).ConfigureAwait(false);
          cancel.ThrowIfCancellationRequested();
          bool changed = false;
          var items = page.Items ?? Array.Empty<YouTubeItem>();
          for (int index = 0; index < items.Count; index++)
          {
            var item = items[index];
            if (item == null)
              continue;
            if (!string.IsNullOrEmpty(item.DeletedId) || !string.IsNullOrEmpty(item.BannedAuthorId))
            {
              // A repaired cursor can serve older history after a deletion.
              Remember(item.DeletedId);
              for (int i = window.Count - 1; i >= 0; i--)
              {
                if (
                  (!string.IsNullOrEmpty(item.DeletedId) && window[i].Id == item.DeletedId)
                  || (!string.IsNullOrEmpty(item.BannedAuthorId) && window[i].Author == item.BannedAuthorId)
                )
                {
                  window.RemoveAt(i);
                  changed = true;
                }
              }
            }
            if (item.Line == null || !Remember(item.Id))
              continue;
            window.Add((item.Id, item.AuthorId, item.Line));
            if (window.Count > ChatLine.Capacity)
              window.RemoveAt(0);
            changed = true;
          }
          if (changed)
          {
            // A page can add and then retract the same row. Compare the
            // final window before allocating anything for the game thread.
            bool differs = window.Count != lastSnapshot.Length;
            for (int i = 0; !differs && i < window.Count; i++)
              differs = !ReferenceEquals(window[i].Line, lastSnapshot[i]);
            if (differs)
            {
              var snapshot = window.Count == 0 ? Array.Empty<ChatLine>() : new ChatLine[window.Count];
              for (int i = 0; i < window.Count; i++)
                snapshot[i] = window[i].Line;
              lastSnapshot = snapshot;
              publish(snapshot);
            }
          }
          token = page.NextToken;
          backoff = 1000;
          failures = 0;
          // A single page can lose its cursor during a server transition.
          // Check a fresh popout before retiring this broadcast. Keep
          // the window and seen IDs so its initial history cannot replay.
          if (!page.HasContinuation)
          {
            if (refreshing)
            {
              // A replay popout reports Ended explicitly. A live popout
              // with a missing cursor can recover on the same broadcast.
              status(ConnectionState.Interrupted);
              return;
            }
            refreshing = true;
            chatId = token = null;
            status(ConnectionState.Retrying);
            await delay(1000, cancel).ConfigureAwait(false);
            continue;
          }
          refreshing = false;
          status(ConnectionState.Live);
          if (api is YouTubeApi web)
            await web.WaitAsync(page, cancel).ConfigureAwait(false);
          else
            await delay(Math.Max(1000, page.IntervalMs), cancel).ConfigureAwait(false);
        }
        catch (YouTubeFailure error)
        {
          if (error.Reason == ConnectionState.WebChanged && !refreshing && !string.IsNullOrEmpty(token))
          {
            // A server-side cursor invalidation can also reject the request.
            refreshing = true;
            chatId = token = null;
            status(ConnectionState.Retrying);
            await delay(1000, cancel).ConfigureAwait(false);
            continue;
          }
          if (error.Reason != ConnectionState.NetworkError)
          {
            RetryAfterMs = error.RetryAfterMs;
            status(error.Reason);
            return;
          }
          if (++failures >= 6)
          {
            status(ConnectionState.NetworkError);
            return;
          }
          status(ConnectionState.Retrying);
          await delay(backoff, cancel).ConfigureAwait(false);
          backoff = Math.Min(backoff * 2, 30000);
        }
      }
    }
    catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
  }
}
