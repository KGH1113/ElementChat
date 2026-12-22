using System;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;

namespace ElementChat.YouTube.LiveChat;

// One producer per connection. The game consumes the latest complete window without
// waiting on HTTP, JSON, cancellation callbacks, locks, or a queue of stale pages.
internal sealed class ChatConnection
{
  private readonly CancellationTokenSource _stop = new();
  private ChatLine[] _pending;
  private volatile ConnectionState _state = ConnectionState.Connecting;
  private bool _finished;
  private volatile YouTubeApi _web;
  private ChatPoller _poller;

  // Read on the game thread after the poller's volatile terminal status.
  internal int RetryAfterMs => _poller?.RetryAfterMs ?? 0;
  internal bool PushReady => _web?.PushReady == true;
  internal int Wakeups => _web?.Wakeups ?? 0;

  public ConnectionState State => _state;
  internal string Video { get; }
  internal Task Completion { get; }

  public ChatConnection(string video, Func<IYouTubeApi> create)
  {
    Video = video;
    Completion = Task.Run(async () =>
    {
      try
      {
        using var api = create();
        _web = api as YouTubeApi;
        _poller = new ChatPoller(api, lines => Volatile.Write(ref _pending, lines), state => _state = state);
        await _poller.RunAsync(video, _stop.Token).ConfigureAwait(false);
      }
      catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
      catch (Exception)
      {
        // Do not pass request exceptions across this boundary.
        _state = ConnectionState.NetworkError;
      }
      finally
      {
        lock (_stop)
        {
          _finished = true;
          _stop.Dispose();
        }
      }
    });
  }

  public ChatLine[] Take() => Volatile.Read(ref _pending) == null ? null : Interlocked.Exchange(ref _pending, null);

  public void Stop()
  {
    // HttpClient cancellation may synchronously close a socket. Keep it off Unity's thread.
    if (!Completion.IsCompleted)
      Task.Run(() =>
      {
        lock (_stop)
          if (!_finished)
            _stop.Cancel();
      });
  }
}
