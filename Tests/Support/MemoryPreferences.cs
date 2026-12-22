using ElementChat.Session;

namespace ElementChat.Tests.Support;

// The player's choices for one test, in place of PlayerPrefs.
internal sealed class MemoryPreferences : IChatPreferences
{
  public bool SaveChatInReplays { get; set; } = true;
  public string Channel { get; set; } = "";
}
