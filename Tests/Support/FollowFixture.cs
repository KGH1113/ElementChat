using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.LiveChat;
using ElementChat.YouTube.Web;

namespace ElementChat.Tests.Support;

// A channel listing and chats that a test scripts.
internal static class FollowFixture
{
  public const string Channel = "UCabcdefghijklmnopqrstuv";
  public const string A = "stream-aaaa",
    B = "stream-bbbb",
    C = "stream-cccc";

  public sealed class Listing : IChannelDirectory
  {
    public string ChannelId => Channel;
    public volatile string[] Live = Array.Empty<string>();
    public volatile ConnectionState Error;
    public int RetryAfterMs;
    public volatile bool Closed;
    public TaskCompletionSource<string[]> Gate;
    public int Calls;

    public Task<string[]> LiveAsync(CancellationToken cancel)
    {
      Interlocked.Increment(ref Calls);
      if (Error != ConnectionState.Idle)
        throw new YouTubeFailure(Error, retryAfterMs: RetryAfterMs);
      return Gate?.Task ?? Task.FromResult(Live);
    }

    public void Dispose() => Closed = true;
  }

  public sealed class Stream : IYouTubeApi
  {
    private readonly ConcurrentDictionary<string, Stream> _byId;
    public readonly TaskCompletionSource<YouTubePage> Page = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public readonly TaskCompletionSource<YouTubePage> Next = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public volatile bool Closed;

    public Stream(ConcurrentDictionary<string, Stream> byId) => _byId = byId;

    public Task<string> ResolveAsync(string video, CancellationToken cancel)
    {
      _byId[video] = this;
      return Task.FromResult(video);
    }

    public Task<YouTubePage> ReadAsync(string chat, string token, CancellationToken cancel) =>
      string.IsNullOrEmpty(token) ? Page.Task : Next.Task;

    public void Dispose() => Closed = true;

    public void Deliver(string message, bool ended = false, int intervalMs = 60000) =>
      Page.SetResult(
        new YouTubePage
        {
          Items = new[]
          {
            new YouTubeItem
            {
              Id = "same-id",
              Line = new ChatLine { Name = "Sora", Text = message },
            },
          },
          NextToken = ended ? "" : "next",
          IntervalMs = intervalMs,
        }
      );
  }
}
