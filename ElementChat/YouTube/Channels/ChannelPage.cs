using System;
using System.Buffers;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.Channels;

// What a channel page tells: its channel ID and the public web client version.
internal sealed class ChannelPage
{
  private static readonly Regex Canonical = new Regex(
    @"rel=""canonical""\s+href=""https://(?:www\.)?youtube\.com/channel/(UC[A-Za-z0-9_-]{22})/?"""
  );
  private static readonly Regex Identifier = new Regex(@"itemprop=""identifier""\s+content=""(UC[A-Za-z0-9_-]{22})""");
  private static readonly byte[] VersionMarker = Encoding.ASCII.GetBytes("\"INNERTUBE_CLIENT_VERSION\"");
  private static readonly byte[] CanonicalMarker = Encoding.ASCII.GetBytes("rel=\"canonical\"");
  private static readonly byte[] IdMarker = Encoding.ASCII.GetBytes("itemprop=\"identifier\"");
  private static readonly byte[] MetadataMarker = Encoding.ASCII.GetBytes("\"channelMetadataRenderer\":{");
  private static readonly byte[] ExternalMarker = Encoding.ASCII.GetBytes("\"externalId\"");
  private static readonly Regex ExternalId = new Regex(@"""externalId""\s*:\s*""(UC[A-Za-z0-9_-]{22})""");
  private bool _metadataSeen;

  public string Version { get; private set; }
  public string Id { get; private set; }

  // Set instead of the two above when the page moved.
  public string Redirect { get; set; }

  public bool Complete => Id != null && Version != null;

  // Stop as soon as both the canonical channel and the public web client
  // version are known. No page-sized byte buffer, decoded text or HTML DOM.
  public static async Task<ChannelPage> ReadAsync(HttpResponseMessage response, CancellationToken cancel)
  {
    using var abort = YouTubeHttp.AbortOnCancel(response, cancel);
    using var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
    var page = new ChannelPage();
    const int overlap = 256,
      block = 32768;
    byte[] bytes = ArrayPool<byte>.Shared.Rent(block + overlap);
    try
    {
      int kept = 0,
        remaining = YouTubeHttp.MaxBodyBytes;
      while (remaining > 0)
      {
        cancel.ThrowIfCancellationRequested();
        int n = await input.ReadAsync(bytes, kept, Math.Min(block, remaining), cancel).ConfigureAwait(false);
        if (n == 0)
          break;
        remaining -= n;
        int size = n + kept;
        page.Scan(bytes, size);
        if (page.Complete)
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

  // The markers and captured values are ASCII. Decode only a short window
  // around a match. Overlap keeps tokens split across socket reads intact.
  public void Scan(byte[] bytes, int size)
  {
    Version ??= Match(bytes, size, VersionMarker, YouTubeHttp.ClientVersion);
    Id ??= Match(bytes, size, CanonicalMarker, Canonical) ?? Match(bytes, size, IdMarker, Identifier);
    if (Id != null)
      return;
    int metadata = bytes.AsSpan(0, size).IndexOf(MetadataMarker);
    _metadataSeen |= metadata >= 0;
    if (_metadataSeen)
      Id = Match(bytes, size, ExternalMarker, ExternalId, Math.Max(0, metadata));
  }

  private static string Match(byte[] bytes, int size, byte[] marker, Regex pattern, int start = 0)
  {
    int index = bytes.AsSpan(start, size - start).IndexOf(marker);
    if (index < 0)
      return null;
    index += start;
    var match = pattern.Match(Encoding.ASCII.GetString(bytes, index, Math.Min(256, size - index)));
    return match.Success ? match.Groups[1].Value : null;
  }
}
