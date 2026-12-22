using System;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.LiveChat;

// A WebChannel subscription only wakes the existing reader. It never supplies
// message content. At most one wake can be pending during an HTTP request.
internal sealed class ChatPush : IDisposable
{
  private readonly PushChannel _channel;
  private readonly SemaphoreSlim _signal = new(0, 1);
  private readonly CancellationTokenSource _stop = new();
  private readonly Task _loop;
  private volatile bool _ready;
  private int _wakeups,
    _disposed;
  public bool Ready => _ready;
  public int Wakeups => Volatile.Read(ref _wakeups);
  public Task Completion => _loop;
  public string Failure { get; private set; }

  public ChatPush(YouTubeHttp http, string config, string topic, Func<int, CancellationToken, Task> retryDelay = null)
  {
    _channel = new PushChannel(http, config, topic);
    _loop = Listen(_stop.Token, retryDelay ?? Task.Delay);
  }

  // When notifications are unavailable, a push-only timeout (often two
  // minutes) would make an otherwise healthy chat appear frozen.
  public static int TimeoutMs(int interval, bool listening) =>
    // A healthy socket can still miss individual notifications. Bound the
    // silent interval as well as recovery while the push socket reconnects.
    Math.Min(interval, listening ? 4000 : 2500);

  public async Task WaitAsync(int interval, CancellationToken cancel)
  {
    // Allow bursts to settle and cap request rate, even if the channel is noisy.
    const int floor = 400;
    await Task.Delay(floor, cancel).ConfigureAwait(false);
    if (
      await _signal.WaitAsync(Math.Max(0, TimeoutMs(interval, _ready) - floor), cancel).ConfigureAwait(false) && _ready
    )
      Interlocked.Increment(ref _wakeups);
  }

  public void Dispose()
  {
    if (Interlocked.Exchange(ref _disposed, 1) != 0)
      return;
    _stop.Cancel();
    _ = _loop.ContinueWith(_ => _stop.Dispose(), TaskScheduler.Default);
  }

  private void Notice()
  {
    Failure = null;
    _ready = true;
    Wake();
  }

  private void Wake()
  {
    if (_signal.CurrentCount == 0)
      _signal.Release();
  }

  private async Task Listen(CancellationToken cancel, Func<int, CancellationToken, Task> retryDelay)
  {
    int retry = 2000;
    while (!cancel.IsCancellationRequested)
    {
      int minimum = 0;
      try
      {
        await _channel.Listen(Notice, cancel).ConfigureAwait(false);
      }
      catch (OperationCanceledException) when (cancel.IsCancellationRequested)
      {
        return;
      }
      catch (Exception ex)
      {
        // Never propagate a URL or data from the channel to the log.
        Failure = ex is PushChannelError err ? err.Stage : ex.GetType().Name;
        if (ex is PushChannelError status)
        {
          if (status.Terminal)
            return;
          minimum = status.PauseMs;
        }
      }
      finally
      {
        if (_ready)
        {
          retry = 2000;
          _ready = false;
          // A reader may already be waiting on a long push interval. Resume
          // it once on a lost subscription, then use the polling fallback.
          if (!cancel.IsCancellationRequested)
            Wake();
        }
      }
      try
      {
        // The notification service and chat pages use different hosts. Let
        // the reader continue on its fallback while this subscription rests.
        await retryDelay(Math.Max(retry, minimum), cancel).ConfigureAwait(false);
      }
      catch (OperationCanceledException)
      {
        return;
      }
      retry = Math.Min(60000, retry * 2);
    }
  }
}
