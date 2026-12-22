using System;

namespace ElementChat.YouTube.Channels;

// What a user pasted or typed. It is one of:
// - a video: a bare video ID, or a link to a video (VideoLink);
// - a channel: an @handle (ChannelName), a bare channel ID, a saved
//   reference or a link to a channel page (ChannelLink);
// - anything else, which is neither.
internal static class YouTubeInput
{
  private const int Longest = 2048;

  public static string VideoId(string input)
  {
    string value = Trimmed(input);
    if (value == null)
      return null;
    if (IsVideoId(value))
      return value;
    return VideoLink.Id(value);
  }

  // Normalized channel reference: "@handle", "channel/UC...", "c/name", "user/name", or null.
  // The result is safe to save and passes through Channel() unchanged.
  public static string Channel(string input)
  {
    try
    {
      return ParseChannel(input);
    }
    catch (Exception)
    {
      return null; // malformed text is just "not a channel"
    }
  }

  private static string ParseChannel(string input)
  {
    string value = Trimmed(input);
    if (value == null || HasBlank(value))
      return null;
    if (value[0] == '@')
      return ChannelName.Handle(value);
    if (IsChannelId(value))
      return "channel/" + value;
    return ChannelLink.Reference(value);
  }

  // Null for text that is empty or too long to be either.
  private static string Trimmed(string input) =>
    string.IsNullOrWhiteSpace(input) || input.Length > Longest ? null : input.Trim();

  private static bool HasBlank(string value)
  {
    foreach (char c in value)
      if (c <= ' ' || c == '\\' || c == '\u007f' || c == '\u0085' || char.IsControl(c) || char.IsWhiteSpace(c))
        return true;
    return false;
  }

  public static bool IsChannelId(string id) => id?.Length == 24 && id[0] == 'U' && id[1] == 'C' && Identifier(id);

  public static bool IsVideoId(string id) => id?.Length == 11 && Identifier(id);

  private static bool Identifier(string text)
  {
    foreach (char c in text)
      if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_'))
        return false;
    return true;
  }
}
