using System;
using System.Threading;
using System.Threading.Tasks;

namespace ElementChat;

internal interface IYouTubeApi : IDisposable
{
  Task<string> ResolveAsync(string videoId, CancellationToken cancel);
  Task<YouTubePage> ReadAsync(string chatId, string pageToken, CancellationToken cancel);
}

// No request, URL, credential or raw server message reaches the game.
internal sealed class YouTubeFailure : Exception
{
  public ConnectionState Reason { get; }

  public int StatusCode { get; }

  internal int RetryAfterMs { get; }

  public YouTubeFailure(ConnectionState reason, int statusCode = 0, int retryAfterMs = 0)
  {
    Reason = reason;
    StatusCode = statusCode;
    RetryAfterMs = retryAfterMs;
  }
}
