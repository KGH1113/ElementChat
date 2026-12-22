using System;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.LiveChat;

// Reads one broadcast's pages until it ends, fails for good or is cancelled.
internal sealed class ChatPoller
{
  public int RetryAfterMs { get; private set; }
  private readonly IYouTubeApi _api;
  private readonly Action<ChatLine[]> _publish;
  private readonly Action<ConnectionState> _status;
  private readonly Func<int, CancellationToken, Task> _delay;

  // These outlive a restarted cursor, so its initial history cannot replay.
  private readonly MessageWindow _window = new();
  private readonly ChatCursor _cursor = new();
  private readonly NetworkBackoff _backoff = new();

  public ChatPoller(IYouTubeApi api, Action<ChatLine[]> publish, Action<ConnectionState> status)
    : this(api, publish, status, (ms, token) => Task.Delay(ms, token)) { }

  public ChatPoller(
    IYouTubeApi api,
    Action<ChatLine[]> publish,
    Action<ConnectionState> status,
    Func<int, CancellationToken, Task> delay
  )
  {
    _api = api;
    _publish = publish;
    _status = status;
    _delay = delay;
  }

  // Once per instance.
  public async Task RunAsync(string videoId, CancellationToken cancel)
  {
    _status(ConnectionState.Connecting);
    try
    {
      while (true)
      {
        cancel.ThrowIfCancellationRequested();
        try
        {
          _cursor.ChatId ??= await _api.ResolveAsync(videoId, cancel).ConfigureAwait(false);
          var page = await _api.ReadAsync(_cursor.ChatId, _cursor.Token, cancel).ConfigureAwait(false);
          cancel.ThrowIfCancellationRequested();
          Show(page);
          _cursor.Advance(page.NextToken);
          _backoff.Reset();
          if (page.HasContinuation)
          {
            _cursor.Confirm();
            _status(ConnectionState.Live);
            await _api.WaitAsync(page, _delay, cancel).ConfigureAwait(false);
          }
          // A single page can lose its cursor during a server transition.
          // Check a fresh popout before retiring this broadcast.
          else if (!await TryRestart(cancel).ConfigureAwait(false))
          {
            // A replay popout reports Ended explicitly. A live popout
            // with a missing cursor can recover on the same broadcast.
            _status(ConnectionState.Interrupted);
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
        _window.Apply(items[i]);
    var snapshot = _window.TakeSnapshot();
    if (snapshot != null)
      _publish(snapshot);
  }

  private async Task<bool> TryRestart(CancellationToken cancel)
  {
    if (!_cursor.TryRestart())
      return false;
    _status(ConnectionState.Retrying);
    await _delay(1000, cancel).ConfigureAwait(false);
    return true;
  }

  // False after reporting the state the connection ends in.
  private async Task<bool> TryRecover(YouTubeFailure error, CancellationToken cancel)
  {
    // A server-side cursor invalidation can also reject the request.
    if (
      error.Reason == ConnectionState.WebChanged
      && !string.IsNullOrEmpty(_cursor.Token)
      && await TryRestart(cancel).ConfigureAwait(false)
    )
      return true;
    if (error.Reason != ConnectionState.NetworkError)
    {
      RetryAfterMs = error.RetryAfterMs;
      _status(error.Reason);
      return false;
    }
    if (!_backoff.TryNext(out int ms))
    {
      _status(ConnectionState.NetworkError);
      return false;
    }
    _status(ConnectionState.Retrying);
    await _delay(ms, cancel).ConfigureAwait(false);
    return true;
  }
}
