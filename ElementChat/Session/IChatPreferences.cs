namespace ElementChat.Session;

// The player's choices that outlive a session.
internal interface IChatPreferences
{
  bool SaveChatInReplays { get; set; }

  // "source|channelId" of the channel to follow; empty when there is none.
  string Channel { get; set; }
}
