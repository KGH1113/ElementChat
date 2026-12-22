using System;

namespace ElementChat.YouTube.Channels;

// A pasted web address. It is only read, never opened.
internal static class YouTubeUrl
{
  // The scheme may be left out. Credentials and unusual ports are refused.
  internal static bool TryParse(string value, out Uri uri)
  {
    if (!value.Contains("://"))
      value = "https://" + value;
    return Uri.TryCreate(value, UriKind.Absolute, out uri)
      && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
      && uri.UserInfo.Length == 0
      && uri.IsDefaultPort;
  }

  internal static bool IsSite(string host) =>
    host is "youtube.com" or "www.youtube.com" or "m.youtube.com" or "music.youtube.com";
}
