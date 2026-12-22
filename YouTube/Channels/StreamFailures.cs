using ElementChat.Chat;

namespace ElementChat.YouTube.Channels;

// What a failure means for following a channel.
internal static class StreamFailures
{
  // How long to leave a stream, or the service, alone after this failure.
  internal static int Cooldown(ConnectionState reason, int retryAfterMs) =>
    reason switch
    {
      ConnectionState.Ended => 120000,
      ConnectionState.Forbidden or ConnectionState.RateLimited => System.Math.Max(60000, retryAfterMs),
      ConnectionState.Disabled
      or ConnectionState.WebChanged
      or ConnectionState.NotFound
      or ConnectionState.Interrupted => 30000,
      _ => 5000,
    };

  // The chat may only not have opened yet.
  internal static bool Unready(ConnectionState reason) =>
    reason
      is ConnectionState.Disabled
        or ConnectionState.WebChanged
        or ConnectionState.NotFound
        or ConnectionState.Interrupted;

  // The service refused us, not one stream.
  internal static bool Shared(ConnectionState reason) =>
    reason is ConnectionState.RateLimited or ConnectionState.Forbidden;

  // What to show while waiting after a chat was lost.
  internal static ConnectionState Unavailable(ConnectionState reason) =>
    reason switch
    {
      ConnectionState.Ended or ConnectionState.Interrupted => ConnectionState.Switching,
      ConnectionState.NotFound => ConnectionState.Disabled,
      _ => reason,
    };
}
