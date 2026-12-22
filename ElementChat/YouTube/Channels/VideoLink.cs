using System;

namespace ElementChat.YouTube.Channels;

// A link to one video. The pasted URL itself is never opened. Only its video id goes to Google.
internal static class VideoLink
{
  public static string Id(string link)
  {
    if (!YouTubeUrl.TryParse(link, out Uri uri))
      return null;
    string path = uri.AbsolutePath.Trim('/');
    string id =
      uri.Host == "youtu.be" ? path
      : YouTubeUrl.IsSite(uri.Host) ? FromSite(path, uri.Query)
      : null;
    return YouTubeInput.IsVideoId(id) ? id : null;
  }

  private static string FromSite(string path, string query)
  {
    if (path == "watch" || path == "live_chat")
      return Parameter(query);
    if (
      path.StartsWith("live/", StringComparison.Ordinal)
      || path.StartsWith("embed/", StringComparison.Ordinal)
      || path.StartsWith("shorts/", StringComparison.Ordinal)
    )
      return path.Substring(path.IndexOf('/') + 1);
    return null;
  }

  // The first "v" in the query.
  private static string Parameter(string query)
  {
    foreach (var pair in query.TrimStart('?').Split('&'))
      if (pair.StartsWith("v=", StringComparison.Ordinal))
        return pair.Substring(2);
    return null;
  }
}
