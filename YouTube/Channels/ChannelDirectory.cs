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
  private readonly string _source;
  private readonly YouTubeHttp _web;
  private string _body;
  private bool _filtered = true;
  public string ChannelId { get; private set; }

  public ChannelDirectory(string source, YouTubeHttp client = null)
  {
    _source = YouTubeInput.Channel(source) ?? throw new ArgumentException(nameof(source));
    if (_source.StartsWith("channel/", StringComparison.Ordinal))
      ChannelId = _source.Substring(8);
    _web = client ?? new YouTubeHttp();
  }

  public void Dispose() => _web.Dispose();

  public async Task<string[]> LiveAsync(CancellationToken cancel)
  {
    if (_body == null)
      await Resolve(cancel).ConfigureAwait(false);
    while (true)
    {
      using var request = LiveTabRequest.Create(_body, _filtered);
      try
      {
        return await _web.Send(
            request,
            reader => Parse(reader, ChannelId),
            cancel,
            _filtered ? LiveTabRequest.MaxFilteredBytes : YouTubeHttp.MaxBodyBytes
          )
          .ConfigureAwait(false);
      }
      catch (YouTubeFailure ex) when (_filtered && ex.StatusCode == 400)
      {
        // A renamed field can invalidate the whole selector. Probe once
        // with the same pinned ID, then keep the working form for this client.
        _filtered = false;
      }
      catch (YouTubeFailure ex) when (ex.Reason == ConnectionState.WebChanged || ex.Reason == ConnectionState.NotFound)
      {
        // Refresh the public web client version, retaining the resolved channel.
        _body = null;
        _filtered = true;
        throw;
      }
    }
  }

  // A known channel ID is pinned: a page naming another channel is refused.
  private async Task Resolve(CancellationToken cancel)
  {
    string path = ChannelId == null ? _source : "channel/" + ChannelId;
    var page = await ChannelResolver.FindAsync(_web, path, cancel).ConfigureAwait(false);
    if (ChannelId != null && ChannelId != page.Id)
      throw new YouTubeFailure(ConnectionState.NotFound);
    ChannelId = page.Id;
    _body = LiveTabRequest.Body(ChannelId, page.Version);
  }

  public static string[] Parse(TextReader input, string expectedChannel) => ChannelListing.Read(input, expectedChannel);
}
