namespace ElementChat.Session;

// ElementKit makes the element itself, without arguments, so the overlay and the editing screen cannot be
// handed the session. This is the one place they read it from. Only the composition root sets it.
internal static class CurrentChat
{
  public static IChatSession Session { get; set; } = IdleChatSession.Instance;
}
