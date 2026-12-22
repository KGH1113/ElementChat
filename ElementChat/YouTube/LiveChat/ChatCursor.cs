namespace ElementChat.YouTube.LiveChat;

// Where the next read starts. A cursor that stops working is replaced once from
// a fresh popout; only a page that continues again allows another replacement.
internal sealed class ChatCursor
{
  private bool _restarted;

  // Null until the popout has been asked.
  public string ChatId { get; set; }
  public string Token { get; private set; }

  public void Advance(string next) => Token = next;

  public void Confirm() => _restarted = false;

  public bool TryRestart()
  {
    if (_restarted)
      return false;
    _restarted = true;
    ChatId = Token = null;
    return true;
  }
}
