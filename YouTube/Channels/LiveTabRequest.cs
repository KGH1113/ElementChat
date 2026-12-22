using System;
using System.Net.Http;
using System.Text;
using Newtonsoft.Json;

namespace ElementChat.YouTube.Channels;

// The request for a channel's Live tab, with or without the fields projection.
internal static class LiveTabRequest
{
  public const int MaxFilteredBytes = 128 * 1024;
  private const string StreamsTab = "EgdzdHJlYW1z8gYECgJ6AA%3D%3D";
  private const string Fields =
    "contents/twoColumnBrowseResultsRenderer/tabs/tabRenderer(selected,title,content/richGridRenderer/contents/richItemRenderer/content("
    + "lockupViewModel(contentId,contentImage/thumbnailViewModel/overlays/thumbnailBottomOverlayViewModel/badges/thumbnailBadgeViewModel/badgeStyle),"
    + "videoRenderer(videoId,badges/metadataBadgeRenderer/style,thumbnailOverlays/thumbnailOverlayTimeStatusRenderer/style))),metadata/channelMetadataRenderer/externalId";
  private const string BrowseUrl = ChannelResolver.Origin + "youtubei/v1/browse?prettyPrint=false";
  private static readonly Uri Browse = new(BrowseUrl + "&fields=" + Uri.EscapeDataString(Fields));
  private static readonly Uri FullBrowse = new(BrowseUrl);

  public static string Body(string channelId, string clientVersion) =>
    JsonConvert.SerializeObject(
      new
      {
        context = new
        {
          client = new
          {
            clientName = "WEB",
            clientVersion,
            hl = "en",
          },
        },
        browseId = channelId,
        @params = StreamsTab,
      }
    );

  public static HttpRequestMessage Create(string body, bool filtered) =>
    new(HttpMethod.Post, filtered ? Browse : FullBrowse)
    {
      Content = new StringContent(body, Encoding.UTF8, "application/json"),
    };
}
