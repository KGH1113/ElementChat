namespace ElementChat.Chat;

internal enum ConnectionState
{
  Idle,
  Connecting,
  Live,
  Retrying,
  Ended,
  Disabled,
  NotFound,
  WebChanged,
  RateLimited,
  Forbidden,
  NetworkError,
  Waiting,
  Switching,
  Interrupted, // transport only: a fresh popout still has no continuation
}
