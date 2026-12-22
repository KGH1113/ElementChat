using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.Channels;

// Resolve the handle once, then request only IDs and live badges on the channel's
// Live tab. A channel home page may feature other people's streams or a premiere.
internal sealed class ChannelDirectory : IChannelDirectory
{
  readonly string source;
  readonly YouTubeHttp web;
  string body;
  bool filtered = true;
  public string ChannelId { get; private set; }

  internal ChannelDirectory(string source, YouTubeHttp client = null)
  {
    this.source = YouTubeInput.Channel(source) ?? throw new ArgumentException(nameof(source));
    if (this.source.StartsWith("channel/", StringComparison.Ordinal))
      ChannelId = this.source.Substring(8);
    web = client ?? new YouTubeHttp();
  }

  public void Dispose() => web.Dispose();

  public async Task<string[]> LiveAsync(CancellationToken cancel)
  {
    if (body == null)
      await Resolve(cancel).ConfigureAwait(false);
    while (true)
    {
      using var request = LiveTabRequest.Create(body, filtered);
      try
      {
        return await web.Send(
            request,
            reader => Parse(reader, ChannelId),
            cancel,
            filtered ? LiveTabRequest.MaxFilteredBytes : YouTubeHttp.MaxBodyBytes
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

  // A known channel ID is pinned: a page naming another channel is refused.
  async Task Resolve(CancellationToken cancel)
  {
    string path = ChannelId == null ? source : "channel/" + ChannelId;
    var page = await ChannelResolver.FindAsync(web, path, cancel).ConfigureAwait(false);
    if (ChannelId != null && ChannelId != page.Id)
      throw new YouTubeFailure(ConnectionState.NotFound);
    ChannelId = page.Id;
    body = LiveTabRequest.Body(ChannelId, page.Version);
  }

  internal static string[] Parse(TextReader input, string expectedChannel) =>
    ChannelListing.Read(input, expectedChannel);
}
