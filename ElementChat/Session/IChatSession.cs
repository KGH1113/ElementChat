using ElementChat.Chat;

namespace ElementChat.Session;

// What the element and its editor read from the session and ask of it. Game thread.
internal interface IChatSession
{
  string Source { get; }
  bool IsChannel { get; }
  string Video { get; }
  bool Active { get; }
  ConnectionState Status { get; }
  bool ReplayAvailable { get; }
  bool Playing { get; }
  bool LimitReached { get; }
  bool Record { get; set; }

  // Reading it tells the session the chat is still looked at.
  ChatLine[] Display { get; }
  long NowMs { get; }
  int RetrySeconds { get; }
  bool CanRetry { get; }

  bool Connect(string input);
  void Disconnect();
  void Retry();

  // The element hid its oldest messages as old: a recorded run keeps the moment.
  void Expire();
}
