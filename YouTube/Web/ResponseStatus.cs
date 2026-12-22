using System;
using System.Net.Http;
using ElementChat.Chat;

namespace ElementChat.YouTube.Web;

// What an unsuccessful response means for the connection, and how long it asks us to wait.
internal static class ResponseStatus
{
  internal static int RetryAfterMs(HttpResponseMessage response)
  {
    var retry = response.Headers.RetryAfter;
    // Use the server's own clock when the delay is expressed as an HTTP date.
    TimeSpan? delay = retry?.Delta ?? (retry?.Date - (response.Headers.Date ?? DateTimeOffset.UtcNow));
    return (int)Math.Min(int.MaxValue, Math.Max(0, Math.Ceiling(delay.GetValueOrDefault().TotalMilliseconds)));
  }

  internal static YouTubeFailure Failure(HttpResponseMessage response)
  {
    int status = (int)response.StatusCode;
    int ms = RetryAfterMs(response);
    var state = status switch
    {
      404 => ConnectionState.NotFound,
      408 => ConnectionState.NetworkError,
      429 => ConnectionState.RateLimited,
      503 when ms > 0 => ConnectionState.RateLimited,
      400 => ConnectionState.WebChanged,
      >= 300 and < 500 => ConnectionState.Forbidden,
      _ => ConnectionState.NetworkError,
    };
    return new YouTubeFailure(state, status, ms);
  }
}
