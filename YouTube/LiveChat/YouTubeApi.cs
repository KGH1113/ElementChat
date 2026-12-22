using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.Web;
using Newtonsoft.Json;

namespace ElementChat.YouTube.LiveChat;

// Public popout only. The player supplies a video ID, never an HTTP destination.
// One instance per connection. Never import browser cookies or execute page scripts.
internal sealed class YouTubeApi : IYouTubeApi
{
  private const string Origin = "https://www.youtube.com";
  private const string ChatUrl = Origin + "/youtubei/v1/live_chat/get_live_chat?prettyPrint=false";

  // Most of a chat response is thumbnails, context menus, tracking and
  // duplicate tickers. Keep all moderation and paid/member message variants.
  private const string ChatFields =
    "continuationContents/liveChatContinuation(continuations,actions("
    + "removeChatItemAction/targetItemId,markChatItemAsDeletedAction/targetItemId,"
    + "markChatItemsByAuthorAsDeletedAction/externalChannelId,addChatItemAction/item("
    + "liveChatTextMessageRenderer(id,authorExternalChannelId,authorName,authorBadges,message),"
    + "liveChatPaidMessageRenderer,liveChatPaidStickerRenderer,liveChatMembershipItemRenderer,"
    + "liveChatSponsorshipsGiftPurchaseAnnouncementRenderer,liveChatSponsorshipsGiftRedemptionAnnouncementRenderer)))";
  private static readonly Uri Filtered = new Uri(ChatUrl + "&fields=" + Uri.EscapeDataString(ChatFields));
  private static readonly Uri Full = new Uri(ChatUrl);
  public bool UseProjection { get; private set; } = true;
  private readonly YouTubeHttp _http;
  private readonly ChatSignal _signal;
  private string _version;
  public string SignalFailure => _signal.Failure;
  public bool PushReady => _signal.Ready;
  public int Wakeups => _signal.Wakeups;

  public YouTubeApi()
    : this(new YouTubeHttp()) { }

  public YouTubeApi(HttpMessageHandler handler)
    : this(new YouTubeHttp(handler)) { }

  private YouTubeApi(YouTubeHttp web)
  {
    _http = web;
    _signal = new ChatSignal(web);
  }

  public void Dispose()
  {
    _signal.Dispose();
    _http.Dispose();
  }

  public Task WaitAsync(YouTubePage page, Func<int, CancellationToken, Task> delay, CancellationToken cancel) =>
    _signal.WaitAsync(page, delay, cancel);

  public async Task<string> ResolveAsync(string videoId, CancellationToken cancel)
  {
    if (!YouTubeInput.IsVideoId(videoId))
      throw new YouTubeFailure(ConnectionState.NotFound);
    using var request = new HttpRequestMessage(
      HttpMethod.Get,
      Origin + "/live_chat?v=" + videoId + "&is_popout=1&hl=en"
    );
    var initial = await _http.SendStream(request, WebChatStartReader.ReadAsync, cancel).ConfigureAwait(false);
    _version = initial.Version;
    _signal.Expect(initial.SignalConfig, "chat~" + videoId);
    return initial.Token;
  }

  public async Task<YouTubePage> ReadAsync(string chatId, string pageToken, CancellationToken cancel)
  {
    string token = string.IsNullOrEmpty(pageToken) ? chatId : pageToken;
    if (_version == null || !ContinuationReader.IsToken(token))
      throw new YouTubeFailure(ConnectionState.WebChanged);
    var payload = new
    {
      context = new
      {
        client = new
        {
          clientName = "WEB",
          clientVersion = _version,
          hl = "en",
        },
      },
      continuation = token,
    };
    string body = JsonConvert.SerializeObject(payload);
    while (true)
    {
      using var request = new HttpRequestMessage(HttpMethod.Post, UseProjection ? Filtered : Full);
      request.Content = new StringContent(body, Encoding.UTF8, "application/json");
      try
      {
        return await _http.Send(request, YouTubePageParser.Parse, cancel).ConfigureAwait(false);
      }
      catch (YouTubeFailure e) when (UseProjection && e.StatusCode == 400)
      {
        // A schema change can invalidate a fields selector. Retry the same
        // continuation once without it, then keep the full endpoint.
        UseProjection = false;
      }
    }
  }
}
