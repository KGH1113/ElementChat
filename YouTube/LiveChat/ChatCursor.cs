namespace ElementChat.YouTube.LiveChat;

// Where the next read starts. A cursor that stops working is replaced once from
// a fresh popout; only a page that continues again allows another replacement.
internal sealed class ChatCursor
{
  private bool restarted;

  // Null until the popout has been asked.
  internal string ChatId { get; set; }
  internal string Token { get; private set; }

  internal void Advance(string next) => Token = next;

  internal void Confirm() => restarted = false;

  internal bool TryRestart()
  {
    if (restarted)
      return false;
    restarted = true;
    ChatId = Token = null;
    return true;
  }
}
