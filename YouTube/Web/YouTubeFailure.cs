using System;
using ElementChat.Chat;

namespace ElementChat.YouTube.Web;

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
