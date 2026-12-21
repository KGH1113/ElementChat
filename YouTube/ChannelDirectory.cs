using System;
using System.Buffers;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace ElementChat;

internal interface IChannelDirectory : IDisposable
{
  string ChannelId { get; }
  Task<string[]> LiveAsync(CancellationToken cancel);
}

// Resolve the handle once, then request only IDs and live badges on the channel's
// Live tab. A channel home page may feature other people's streams or a premiere.
internal sealed class ChannelDirectory : IChannelDirectory
{
  const string Origin = "https://www.youtube.com/";
  const string StreamsTab = "EgdzdHJlYW1z8gYECgJ6AA%3D%3D";
  const string Fields =
    "contents/twoColumnBrowseResultsRenderer/tabs/tabRenderer(selected,title,content/richGridRenderer/contents/richItemRenderer/content("
    + "lockupViewModel(contentId,contentImage/thumbnailViewModel/overlays/thumbnailBottomOverlayViewModel/badges/thumbnailBadgeViewModel/badgeStyle),"
    + "videoRenderer(videoId,badges/metadataBadgeRenderer/style,thumbnailOverlays/thumbnailOverlayTimeStatusRenderer/style))),metadata/channelMetadataRenderer/externalId";
  const string BrowseUrl = Origin + "youtubei/v1/browse?prettyPrint=false";
  static readonly Uri Browse = new(BrowseUrl + "&fields=" + Uri.EscapeDataString(Fields));
  static readonly Uri FullBrowse = new(BrowseUrl);
  static readonly Regex Canonical = new Regex(
    @"rel=""canonical""\s+href=""https://(?:www\.)?youtube\.com/channel/(UC[A-Za-z0-9_-]{22})/?"""
  );
  static readonly Regex Identifier = new Regex(@"itemprop=""identifier""\s+content=""(UC[A-Za-z0-9_-]{22})""");
  static readonly byte[] VersionMarker = Encoding.ASCII.GetBytes("\"INNERTUBE_CLIENT_VERSION\"");
  static readonly byte[] CanonicalMarker = Encoding.ASCII.GetBytes("rel=\"canonical\"");
  static readonly byte[] IdMarker = Encoding.ASCII.GetBytes("itemprop=\"identifier\"");
  static readonly byte[] MetadataMarker = Encoding.ASCII.GetBytes("\"channelMetadataRenderer\":{");
  static readonly byte[] ExternalMarker = Encoding.ASCII.GetBytes("\"externalId\"");
  static readonly Regex ExternalId = new Regex(@"""externalId""\s*:\s*""(UC[A-Za-z0-9_-]{22})""");
  readonly string source;
  readonly YouTubeApi web;
  string body;
  bool filtered = true;
  public string ChannelId { get; private set; }

  internal ChannelDirectory(string source, YouTubeApi client = null)
  {
    this.source = YouTubeInput.Channel(source) ?? throw new ArgumentException(nameof(source));
    if (this.source.StartsWith("channel/", StringComparison.Ordinal))
      ChannelId = this.source.Substring(8);
    web = client ?? new YouTubeApi();
  }

  public void Dispose() => web.Dispose();

  public async Task<string[]> LiveAsync(CancellationToken cancel)
  {
    if (body == null)
      await Resolve(cancel).ConfigureAwait(false);
    while (true)
    {
      using var request = new HttpRequestMessage(HttpMethod.Post, filtered ? Browse : FullBrowse);
      request.Content = new StringContent(body, Encoding.UTF8, "application/json");
      try
      {
        return await web.Send(
            request,
            reader => Parse(reader, ChannelId),
            cancel,
            filtered ? 128 * 1024 : YouTubeApi.MaxBodyBytes
          )
          .ConfigureAwait(false);
      }
      catch (YouTubeFailure ex) when (filtered && ex.StatusCode == 400)
      {
        // A renamed field can invalidate the whole selector. Probe once
        // with the same pinned ID, then keep the working form for this client.
        filtered = false;
      }
      catch (YouTubeFailure ex) when (ex.Reason == ConnectionState.WebChanged || ex.Reason == ConnectionState.NotFound)
      {
        // Refresh the public web client version, retaining the resolved channel.
        body = null;
        filtered = true;
        throw;
      }
    }
  }

  sealed class Page
  {
    public string Version,
      Id,
      Redirect;
    public bool Metadata;
  }

  async Task Resolve(CancellationToken cancel)
  {
    string path = ChannelId == null ? source : "channel/" + ChannelId;
    for (int step = 0; step < 3; step++)
    {
      // Never follow a supplied URL. Rebuild only a validated YouTube path.
      using var request = new HttpRequestMessage(HttpMethod.Get, Origin + path + "/streams?hl=en");
      var page = await web.SendStream(
          request,
          Identify,
          cancel,
          redirect: uri =>
          {
            var target = new Uri(new Uri(Origin), uri);
            var next = YouTubeInput.Channel(target.AbsoluteUri);
            if (next == null || target.Scheme != "https")
              throw new YouTubeFailure(ConnectionState.Forbidden);
            return new Page { Redirect = next };
          }
        )
        .ConfigureAwait(false);
      if (page.Redirect != null)
      {
        path = page.Redirect;
        continue;
      }
      if (ChannelId != null && ChannelId != page.Id)
        throw new YouTubeFailure(ConnectionState.NotFound);
      ChannelId = page.Id;
      body = JsonConvert.SerializeObject(
        new
        {
          context = new
          {
            client = new
            {
              clientName = "WEB",
              clientVersion = page.Version,
              hl = "en",
            },
          },
          browseId = ChannelId,
          @params = StreamsTab,
        }
      );
      return;
    }
    throw new YouTubeFailure(ConnectionState.WebChanged);
  }

  // Stop as soon as both the canonical channel and the public web client
  // version are known. No page-sized byte buffer, decoded text or HTML DOM.
  static async Task<Page> Identify(HttpResponseMessage response, CancellationToken cancel)
  {
    using var abort = YouTubeApi.AbortOnCancel(response, cancel);
    using var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
    var page = new Page();
    const int overlap = 256,
      block = 32768;
    byte[] bytes = ArrayPool<byte>.Shared.Rent(block + overlap);
    try
    {
      int kept = 0,
        remaining = YouTubeApi.MaxBodyBytes;
      while (remaining > 0)
      {
        cancel.ThrowIfCancellationRequested();
        int n = await input.ReadAsync(bytes, kept, Math.Min(block, remaining), cancel).ConfigureAwait(false);
        if (n == 0)
          break;
        remaining -= n;
        int size = n + kept;
        Scan(page, bytes, size);
        if (page.Id != null && page.Version != null)
          return page;
        kept = Math.Min(overlap, size);
        Buffer.BlockCopy(bytes, size - kept, bytes, 0, kept);
      }
      throw new YouTubeFailure(ConnectionState.WebChanged);
    }
    finally
    {
      ArrayPool<byte>.Shared.Return(bytes, true);
    }
  }

  static void Scan(Page page, byte[] bytes, int size)
  {
    // The markers and captured values are ASCII. Decode only a short window
    // around a match. Overlap keeps tokens split across socket reads intact.
    string Match(byte[] marker, Regex pattern, int start = 0)
    {
      int index = bytes.AsSpan(start, size - start).IndexOf(marker);
      if (index < 0)
        return null;
      index += start;
      var match = pattern.Match(Encoding.ASCII.GetString(bytes, index, Math.Min(256, size - index)));
      return match.Success ? match.Groups[1].Value : null;
    }

    page.Version ??= Match(VersionMarker, WebChatStart.Client);
    page.Id ??= Match(CanonicalMarker, Canonical) ?? Match(IdMarker, Identifier);
    if (page.Id != null)
      return;
    int metadata = bytes.AsSpan(0, size).IndexOf(MetadataMarker);
    page.Metadata |= metadata >= 0;
    if (page.Metadata)
      page.Id = Match(ExternalMarker, ExternalId, Math.Max(0, metadata));
  }

  internal static string[] Parse(TextReader input, string expectedChannel) =>
    ChannelListing.Read(input, expectedChannel);
}
