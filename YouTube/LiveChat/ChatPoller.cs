using System;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.LiveChat;

// Reads one broadcast's pages until it ends, fails for good or is cancelled.
internal sealed class ChatPoller
{
  internal int RetryAfterMs { get; private set; }
  private readonly IYouTubeApi api;
  private readonly Action<ChatLine[]> publish;
  private readonly Action<ConnectionState> status;
  private readonly Func<int, CancellationToken, Task> delay;

  // These outlive a restarted cursor, so its initial history cannot replay.
  private readonly MessageWindow window = new();
  private readonly ChatCursor cursor = new();
  private readonly NetworkBackoff backoff = new();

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

  // Once per instance.
  public async Task RunAsync(string videoId, CancellationToken cancel)
  {
    status(ConnectionState.Connecting);
    try
    {
      while (true)
      {
        cancel.ThrowIfCancellationRequested();
        try
        {
          cursor.ChatId ??= await api.ResolveAsync(videoId, cancel).ConfigureAwait(false);
          var page = await api.ReadAsync(cursor.ChatId, cursor.Token, cancel).ConfigureAwait(false);
          cancel.ThrowIfCancellationRequested();
          Show(page);
          cursor.Advance(page.NextToken);
          backoff.Reset();
          if (page.HasContinuation)
          {
            cursor.Confirm();
            status(ConnectionState.Live);
            await api.WaitAsync(page, delay, cancel).ConfigureAwait(false);
          }
          // A single page can lose its cursor during a server transition.
          // Check a fresh popout before retiring this broadcast.
          else if (!await TryRestart(cancel).ConfigureAwait(false))
          {
            // A replay popout reports Ended explicitly. A live popout
            // with a missing cursor can recover on the same broadcast.
            status(ConnectionState.Interrupted);
            return;
          }
        }
        catch (YouTubeFailure error)
        {
          if (!await TryRecover(error, cancel).ConfigureAwait(false))
            return;
        }
      }
    }
    catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
  }

  private void Show(YouTubePage page)
  {
    var items = page.Items ?? Array.Empty<YouTubeItem>();
    for (int i = 0; i < items.Count; i++)
      if (items[i] != null)
        window.Apply(items[i]);
    var snapshot = window.TakeSnapshot();
    if (snapshot != null)
      publish(snapshot);
  }

  private async Task<bool> TryRestart(CancellationToken cancel)
  {
    if (!cursor.TryRestart())
      return false;
    status(ConnectionState.Retrying);
    await delay(1000, cancel).ConfigureAwait(false);
    return true;
  }

  // False after reporting the state the connection ends in.
  private async Task<bool> TryRecover(YouTubeFailure error, CancellationToken cancel)
  {
    // A server-side cursor invalidation can also reject the request.
    if (
      error.Reason == ConnectionState.WebChanged
      && !string.IsNullOrEmpty(cursor.Token)
      && await TryRestart(cancel).ConfigureAwait(false)
    )
      return true;
    if (error.Reason != ConnectionState.NetworkError)
    {
      RetryAfterMs = error.RetryAfterMs;
      status(error.Reason);
      return false;
    }
    if (!backoff.TryNext(out int ms))
    {
      status(ConnectionState.NetworkError);
      return false;
    }
    status(ConnectionState.Retrying);
    await delay(ms, cancel).ConfigureAwait(false);
    return true;
  }
}
