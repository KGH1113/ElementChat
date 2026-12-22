using System;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.Channels;

// One lookup may be in flight. A completed task from a previous channel can
// never publish into this one.
internal sealed class ChannelLookup : IDisposable
{
  internal readonly struct Result
  {
    public readonly string[] Videos; // null when the lookup failed
    public readonly ConnectionState Failure;
    public readonly int RetryAfterMs;

    public Result(string[] videos, ConnectionState failure = ConnectionState.Idle, int retryAfterMs = 0)
    {
      Videos = videos;
      Failure = failure;
      RetryAfterMs = retryAfterMs;
    }
  }

  readonly CancellationTokenSource stop = new();
  readonly Func<IChannelDirectory> create;
  IChannelDirectory directory;
  Task<Result> pending;

  internal ChannelLookup(Func<IChannelDirectory> create) => this.create = create;

  internal bool Running => pending != null;

  // The result in flight will be ignored.
  internal bool Discarding { get; private set; }

  // Read only after a successful result.
  internal string ChannelId => directory.ChannelId;

  internal void Start() => pending = Task.Run(Query);

  internal void Discard() => Discarding = pending != null;

  internal bool TryFinish(out Result result, out bool discarded)
  {
    result = default;
    discarded = false;
    if (pending == null || !pending.IsCompleted)
      return false;
    result = pending.GetAwaiter().GetResult();
    pending = null;
    discarded = Discarding;
    Discarding = false;
    return true;
  }

  async Task<Result> Query()
  {
    try
    {
      stop.Token.ThrowIfCancellationRequested();
      directory ??= create();
      return new Result(await directory.LiveAsync(stop.Token).ConfigureAwait(false));
    }
    catch (YouTubeFailure failure)
    {
      return new Result(null, failure.Reason, failure.RetryAfterMs);
    }
    catch (Exception)
    {
      return new Result(null, ConnectionState.NetworkError);
    }
  }

  public void Dispose()
  {
    var work = pending;
    // Cancellation can synchronously tear down a socket on Unity Mono.
    _ = Task.Run(async () =>
    {
      try
      {
        stop.Cancel();
        if (work != null)
          await work.ConfigureAwait(false);
      }
      finally
      {
        directory?.Dispose();
        stop.Dispose();
      }
    });
  }
}
