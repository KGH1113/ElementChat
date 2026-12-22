using ElementChat.YouTube.Channels;

namespace ElementChat.Editing.Connection;

// Reads what was typed or copied, so the panel can say what Connect will do before it is pressed.
internal static class SourceInput
{
  public static InputKind Kind(string text)
  {
    if (string.IsNullOrWhiteSpace(text))
      return InputKind.Nothing;
    if (YouTubeInput.VideoId(text) != null)
      return InputKind.Video;
    if (YouTubeInput.Channel(text) != null)
      return InputKind.Channel;
    // Keep partial handles quiet while typing. A pasted URL or bare channel
    // name should explain why the connect button is disabled.
    if (text.Contains("/") || text.Contains(":") || text.Contains("youtube."))
      return InputKind.LinkHelp;
    if (text.TrimStart().StartsWith("@", System.StringComparison.Ordinal) || text.Length < 3)
      return InputKind.Nothing;
    return InputKind.NameHelp;
  }
}
