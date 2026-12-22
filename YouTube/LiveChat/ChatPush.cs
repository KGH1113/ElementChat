using System;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.LiveChat;

// A WebChannel subscription only wakes the existing reader. It never supplies
// message content. At most one wake can be pending during an HTTP request.
internal sealed class ChatPush : IDisposable
{
  readonly PushChannel channel;
  readonly SemaphoreSlim signal = new(0, 1);
  readonly CancellationTokenSource stop = new();
  readonly Task loop;
  volatile bool ready;
  int wakeups,
    disposed;
  public bool Ready => ready;
  public int Wakeups => Volatile.Read(ref wakeups);
  internal Task Completion => loop;
  internal string Failure { get; private set; }

  public ChatPush(YouTubeHttp http, string config, string topic, Func<int, CancellationToken, Task> retryDelay = null)
  {
    channel = new PushChannel(http, config, topic);
    loop = Listen(stop.Token, retryDelay ?? Task.Delay);
  }

  // When notifications are unavailable, a push-only timeout (often two
  // minutes) would make an otherwise healthy chat appear frozen.
  internal static int TimeoutMs(int interval, bool listening) =>
    // A healthy socket can still miss individual notifications. Bound the
    // silent interval as well as recovery while the push socket reconnects.
    Math.Min(interval, listening ? 4000 : 2500);

  internal async Task WaitAsync(int interval, CancellationToken cancel)
  {
    // Allow bursts to settle and cap request rate, even if the channel is noisy.
    const int floor = 400;
    await Task.Delay(floor, cancel).ConfigureAwait(false);
    if (await signal.WaitAsync(Math.Max(0, TimeoutMs(interval, ready) - floor), cancel).ConfigureAwait(false) && ready)
      Interlocked.Increment(ref wakeups);
  }

  public void Dispose()
  {
    if (Interlocked.Exchange(ref disposed, 1) != 0)
      return;
    stop.Cancel();
    _ = loop.ContinueWith(_ => stop.Dispose(), TaskScheduler.Default);
  }

  void Notice()
  {
    Failure = null;
    ready = true;
    Wake();
  }

  void Wake()
  {
    if (signal.CurrentCount == 0)
      signal.Release();
  }

  async Task Listen(CancellationToken cancel, Func<int, CancellationToken, Task> retryDelay)
  {
    int retry = 2000;
    while (!cancel.IsCancellationRequested)
    {
      int minimum = 0;
      try
      {
        await channel.Listen(Notice, cancel).ConfigureAwait(false);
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
        if (ready)
        {
          retry = 2000;
          ready = false;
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
