using System;
using ElementChat.Chat;

namespace ElementChat.Session;

// The session while the mod is off: nothing is connected and nothing can be.
internal sealed class IdleChatSession : IChatSession
{
  public static readonly IdleChatSession Instance = new();

  private IdleChatSession() { }

  public string Source => "";
  public bool IsChannel => false;
  public string Video => "";
  public bool Active => false;
  public ConnectionState Status => ConnectionState.Idle;
  public bool ReplayAvailable => false;
  public bool Playing => false;
  public bool LimitReached => false;
  public bool Record
  {
    get => false;
    set { }
  }
  public ChatLine[] Display => Array.Empty<ChatLine>();
  public long NowMs => 0;
  public int RetrySeconds => 0;
  public bool CanRetry => false;

  public bool Connect(string input) => false;

  public void Disconnect() { }

  public void Retry() { }

  public void Expire() { }
}
