using System;
using System.Net.Http;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.LiveChat;

// The notification service refused a step: whether to give up, and how long to leave it alone.
internal sealed class PushChannelError : Exception
{
  public readonly string Stage;
  public readonly bool Terminal;
  public readonly int PauseMs;

  public PushChannelError(string stage, HttpResponseMessage response)
  {
    int status = (int)response.StatusCode;
    Stage = stage + " " + status;
    Terminal = status is 401 or 403 or 404;
    int retry = ResponseStatus.RetryAfterMs(response);
    PauseMs = status == 429 ? Math.Max(60000, retry) : retry;
  }
}
