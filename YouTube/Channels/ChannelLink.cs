using System;

namespace ElementChat.YouTube.Channels;

// A link to a channel page, or the saved form of one ("channel/", "c/", "user/").
internal static class ChannelLink
{
  private static readonly string[] Tabs =
  {
    "live",
    "streams",
    "videos",
    "shorts",
    "featured",
    "about",
    "community",
    "playlists",
    "releases",
    "podcasts",
    "store",
    "membership",
    "channels",
    "search",
  };

  public static string Reference(string value)
  {
    // Uri would resolve dot segments into another channel's path.
    if (HasDotSegment(value))
      return null;
    if (
      value.StartsWith("channel/", StringComparison.Ordinal)
      || value.StartsWith("c/", StringComparison.Ordinal)
      || value.StartsWith("user/", StringComparison.Ordinal)
    )
      value = "https://www.youtube.com/" + value; // the saved form
    if (!YouTubeUrl.TryParse(value, out Uri uri) || !YouTubeUrl.IsSite(uri.Host))
      return null;
    // Query and fragment (tracking such as ?si= or ?feature=) are dropped.
    string[] parts = Segments(uri.AbsolutePath);
    return parts == null ? null : FromPath(parts);
  }

  private static bool HasDotSegment(string value) =>
    value.Contains("/./")
    || value.Contains("/../")
    || value.EndsWith("/.", StringComparison.Ordinal)
    || value.EndsWith("/..", StringComparison.Ordinal);

  // The decoded path segments, or null when one is empty or unsafe.
  private static string[] Segments(string path)
  {
    if (path.EndsWith("/", StringComparison.Ordinal))
      path = path.Substring(0, path.Length - 1);
    string[] parts = path.Substring(path.StartsWith("/", StringComparison.Ordinal) ? 1 : 0).Split('/');
    for (int i = 0; i < parts.Length; i++)
    {
      string part = Decode(parts[i]);
      if (part == null || part.Length == 0)
        return null;
      parts[i] = part;
    }
    return parts;
  }

  // The channel's own segments, optionally followed by one of its tabs.
  private static string FromPath(string[] parts)
  {
    string head = parts[0];
    int used;
    string result;
    if (head[0] == '@')
    {
      result = ChannelName.Handle(head);
      used = 1;
    }
    else if (parts.Length >= 2 && head == "channel")
    {
      result = YouTubeInput.IsChannelId(parts[1]) ? "channel/" + parts[1] : null;
      used = 2;
    }
    else if (parts.Length >= 2 && (head == "c" || head == "user"))
    {
      result = ChannelName.IsLegacy(parts[1]) ? head + "/" + parts[1].Normalize() : null;
      used = 2;
    }
    else
      return null;
    if (result == null || parts.Length > used + 1)
      return null;
    if (parts.Length == used + 1 && Array.IndexOf(Tabs, parts[used]) < 0)
      return null;
    return result;
  }

  // One path segment, percent-decoded once. Null when it hides a separator or an escape.
  private static string Decode(string part)
  {
    string text;
    try
    {
      text = Uri.UnescapeDataString(part);
    }
    catch (Exception)
    {
      return null;
    }
    foreach (char c in text)
      if (
        c == '/'
        || c == '\\'
        || c == '?'
        || c == '#'
        || c == '%'
        || c == '\uFFFD'
        || c <= ' '
        || char.IsControl(c)
        || char.IsWhiteSpace(c)
      )
        return null;
    return text;
  }
}
