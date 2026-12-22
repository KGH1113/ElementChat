using System;
using System.Globalization;

namespace ElementChat.YouTube.Channels;

internal static class YouTubeInput
{
  public static string VideoId(string input)
  {
    if (string.IsNullOrWhiteSpace(input) || input.Length > 2048)
      return null;
    string value = input.Trim();
    if (IsVideoId(value))
      return value;
    if (!value.Contains("://"))
      value = "https://" + value;
    if (
      !Uri.TryCreate(value, UriKind.Absolute, out Uri uri)
      || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
      || uri.UserInfo.Length > 0
      || !uri.IsDefaultPort
    )
      return null;

    // The pasted URL itself is never opened. Only its video id goes to Google.
    string path = uri.AbsolutePath.Trim('/');
    string id = null;
    switch (uri.Host)
    {
      case "youtu.be":
        id = path;
        break;
      case "youtube.com":
      case "www.youtube.com":
      case "m.youtube.com":
      case "music.youtube.com":
        if (path == "watch" || path == "live_chat")
        {
          foreach (var pair in uri.Query.TrimStart('?').Split('&'))
            if (pair.StartsWith("v=", StringComparison.Ordinal))
            {
              id = pair.Substring(2);
              break;
            }
        }
        else if (
          path.StartsWith("live/", StringComparison.Ordinal)
          || path.StartsWith("embed/", StringComparison.Ordinal)
          || path.StartsWith("shorts/", StringComparison.Ordinal)
        )
          id = path.Substring(path.IndexOf('/') + 1);
        break;
    }
    return IsVideoId(id) ? id : null;
  }

  // Normalized channel reference: "@handle", "channel/UC...", "c/name", "user/name", or null.
  // The result is safe to save and passes through Channel() unchanged.
  internal static string Channel(string input)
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
    if (string.IsNullOrWhiteSpace(input) || input.Length > 2048)
      return null;
    string value = input.Trim();
    foreach (char c in value)
      if (c <= ' ' || c == '\\' || c == '\u007f' || c == '\u0085' || char.IsControl(c) || char.IsWhiteSpace(c))
        return null;
    if (value[0] == '@')
      return Handle(value);
    if (IsChannelId(value))
      return "channel/" + value;
    if (
      value.Contains("/./")
      || value.Contains("/../")
      || value.EndsWith("/.", StringComparison.Ordinal)
      || value.EndsWith("/..", StringComparison.Ordinal)
    )
      return null;
    if (
      value.StartsWith("channel/", StringComparison.Ordinal)
      || value.StartsWith("c/", StringComparison.Ordinal)
      || value.StartsWith("user/", StringComparison.Ordinal)
    )
      value = "https://www.youtube.com/" + value; // the saved form
    else if (!value.Contains("://"))
      value = "https://" + value;
    if (
      !Uri.TryCreate(value, UriKind.Absolute, out Uri uri)
      || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
      || uri.UserInfo.Length > 0
      || !uri.IsDefaultPort
    )
      return null;
    switch (uri.Host)
    {
      case "youtube.com":
      case "www.youtube.com":
      case "m.youtube.com":
      case "music.youtube.com":
        break;
      default:
        return null;
    }

    // Query and fragment (tracking such as ?si= or ?feature=) are dropped.
    string path = uri.AbsolutePath;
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
    string head = parts[0];
    int used;
    string result;
    if (head[0] == '@')
    {
      result = Handle(head);
      used = 1;
    }
    else if (parts.Length >= 2 && head == "channel")
    {
      result = IsChannelId(parts[1]) ? "channel/" + parts[1] : null;
      used = 2;
    }
    else if (parts.Length >= 2 && (head == "c" || head == "user"))
    {
      result = IsLegacyName(parts[1]) ? head + "/" + parts[1].Normalize() : null;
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

  // "@name", up to 30 characters of letters, digits, marks and . _ - (any script).
  // Shortest allowed: 1 for Han/Hangul, 2 for Hiragana/Katakana/Ethiopic, 3 otherwise.
  // A mix of scripts takes the shortest minimum among them.
  private static string Handle(string text)
  {
    string name = text.Substring(1).Normalize(); // NFC so Korean pasted from macOS stays stable
    int minimum = 3;
    if (!Name(name, true, out int length, ref minimum) || length < minimum || length > 30)
      return null;
    return "@" + name;
  }

  private static bool IsLegacyName(string name)
  {
    int minimum = 3;
    return name.Length >= 1 && name.Length <= 100 && Name(name, false, out _, ref minimum);
  }

  private static bool Name(string name, bool dots, out int length, ref int minimum)
  {
    bool word = false;
    length = 0;
    for (int i = 0; i < name.Length; i++)
    {
      char c = name[i];
      length++;
      if (c == '-' || c == '_' || (c == '.' && dots))
        continue;
      if (char.IsLetterOrDigit(name, i))
      {
        word = true;
        int point = char.ConvertToUtf32(name, i);
        if (char.IsHighSurrogate(c))
          i++;
        int need = Minimum(point);
        if (need < minimum)
          minimum = need;
        continue;
      }
      UnicodeCategory kind = CharUnicodeInfo.GetUnicodeCategory(name, i);
      if (kind == UnicodeCategory.NonSpacingMark || kind == UnicodeCategory.SpacingCombiningMark)
      {
        if (!word)
          return false;
        continue;
      }
      return false;
    }
    return word;
  }

  // Letters of Han/Hangul may stand alone, Hiragana/Katakana/Ethiopic need two.
  private static int Minimum(int p)
  {
    if (
      (p >= 0x1100 && p <= 0x11FF)
      || (p >= 0x3130 && p <= 0x318F)
      || (p >= 0xA960 && p <= 0xA97F)
      || (p >= 0xAC00 && p <= 0xD7FF)
      || (p >= 0x2E80 && p <= 0x2FDF)
      || (p >= 0x3400 && p <= 0x4DBF)
      || (p >= 0x4E00 && p <= 0x9FFF)
      || (p >= 0xF900 && p <= 0xFAFF)
      || (p >= 0x20000 && p <= 0x323AF)
    )
      return 1;
    if (
      (p >= 0x3040 && p <= 0x30FF)
      || (p >= 0x31F0 && p <= 0x31FF)
      || (p >= 0xFF66 && p <= 0xFF9F)
      || (p >= 0x1B000 && p <= 0x1B16F)
      || (p >= 0x1200 && p <= 0x139F)
      || (p >= 0x2D80 && p <= 0x2DDF)
      || (p >= 0xAB00 && p <= 0xAB2F)
    )
      return 2;
    return 3;
  }

  internal static bool IsChannelId(string id) => id?.Length == 24 && id[0] == 'U' && id[1] == 'C' && Identifier(id);

  public static bool IsVideoId(string id) => id?.Length == 11 && Identifier(id);

  private static bool Identifier(string text)
  {
    foreach (char c in text)
      if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_'))
        return false;
    return true;
  }
}
