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
  internal const string Channel = "UCabcdefghijklmnopqrstuv";
  internal const string A = "stream-aaaa",
    B = "stream-bbbb",
    C = "stream-cccc";

  internal sealed class Listing : IChannelDirectory
  {
    public string ChannelId => Channel;
    internal volatile string[] Live = Array.Empty<string>();
    internal volatile ConnectionState Error;
    internal int RetryAfterMs;
    internal volatile bool Closed;
    internal TaskCompletionSource<string[]> Gate;
    internal int Calls;

    public Task<string[]> LiveAsync(CancellationToken cancel)
    {
      Interlocked.Increment(ref Calls);
      if (Error != ConnectionState.Idle)
        throw new YouTubeFailure(Error, retryAfterMs: RetryAfterMs);
      return Gate?.Task ?? Task.FromResult(Live);
    }

    public void Dispose() => Closed = true;
  }

  internal sealed class Stream : IYouTubeApi
  {
    readonly ConcurrentDictionary<string, Stream> byId;
    public readonly TaskCompletionSource<YouTubePage> Page = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public readonly TaskCompletionSource<YouTubePage> Next = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public volatile bool Closed;

    public Stream(ConcurrentDictionary<string, Stream> byId) => this.byId = byId;

    public Task<string> ResolveAsync(string video, CancellationToken cancel)
    {
      byId[video] = this;
      return Task.FromResult(video);
    }

    public Task<YouTubePage> ReadAsync(string chat, string token, CancellationToken cancel) =>
      string.IsNullOrEmpty(token) ? Page.Task : Next.Task;

    public void Dispose() => Closed = true;

    internal void Deliver(string message, bool ended = false, int intervalMs = 60000) =>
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
