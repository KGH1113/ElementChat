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
  public readonly struct Result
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

  private readonly CancellationTokenSource _stop = new();
  private readonly Func<IChannelDirectory> _create;
  private IChannelDirectory _directory;
  private Task<Result> _pending;

  public ChannelLookup(Func<IChannelDirectory> create) => _create = create;

  public bool Running => _pending != null;

  // The result in flight will be ignored.
  public bool Discarding { get; private set; }

  // Read only after a successful result.
  public string ChannelId => _directory.ChannelId;

  public void Start() => _pending = Task.Run(Query);

  public void Discard() => Discarding = _pending != null;

  public bool TryFinish(out Result result, out bool discarded)
  {
    result = default;
    discarded = false;
    if (_pending == null || !_pending.IsCompleted)
      return false;
    result = _pending.GetAwaiter().GetResult();
    _pending = null;
    discarded = Discarding;
    Discarding = false;
    return true;
  }

  private async Task<Result> Query()
  {
    try
    {
      _stop.Token.ThrowIfCancellationRequested();
      _directory ??= _create();
      return new Result(await _directory.LiveAsync(_stop.Token).ConfigureAwait(false));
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
    var work = _pending;
    // Cancellation can synchronously tear down a socket on Unity Mono.
    _ = Task.Run(async () =>
    {
      try
      {
        _stop.Cancel();
        if (work != null)
          await work.ConfigureAwait(false);
      }
      finally
      {
        _directory?.Dispose();
        _stop.Dispose();
      }
    });
  }
}
