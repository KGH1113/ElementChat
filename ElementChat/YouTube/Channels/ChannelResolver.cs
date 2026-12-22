using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.Channels;

// Finds the page behind a channel reference, following YouTube's own redirects.
internal static class ChannelResolver
{
  public const string Origin = "https://www.youtube.com/";

  public static async Task<ChannelPage> FindAsync(YouTubeHttp web, string path, CancellationToken cancel)
  {
    for (int step = 0; step < 3; step++)
    {
      // Never follow a supplied URL. Rebuild only a validated YouTube path.
      using var request = new HttpRequestMessage(HttpMethod.Get, Origin + path + "/streams?hl=en");
      var page = await web.SendStream(request, ChannelPage.ReadAsync, cancel, redirect: Redirected)
        .ConfigureAwait(false);
      if (page.Redirect == null)
        return page;
      path = page.Redirect;
    }
    throw new YouTubeFailure(ConnectionState.WebChanged);
  }

  private static ChannelPage Redirected(Uri location)
  {
    var target = new Uri(new Uri(Origin), location);
    var next = YouTubeInput.Channel(target.AbsoluteUri);
    if (next == null || target.Scheme != "https")
      throw new YouTubeFailure(ConnectionState.Forbidden);
    return new ChannelPage { Redirect = next };
  }
}
