using System;
using System.Buffers;
using System.IO;
using System.Net;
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
  const string Origin = "https://www.youtube.com";
  const string ChatUrl = Origin + "/youtubei/v1/live_chat/get_live_chat?prettyPrint=false";

  // Most of a chat response is thumbnails, context menus, tracking and
  // duplicate tickers. Keep all moderation and paid/member message variants.
  const string ChatFields =
    "continuationContents/liveChatContinuation(continuations,actions("
    + "removeChatItemAction/targetItemId,markChatItemAsDeletedAction/targetItemId,"
    + "markChatItemsByAuthorAsDeletedAction/externalChannelId,addChatItemAction/item("
    + "liveChatTextMessageRenderer(id,authorExternalChannelId,authorName,authorBadges,message),"
    + "liveChatPaidMessageRenderer,liveChatPaidStickerRenderer,liveChatMembershipItemRenderer,"
    + "liveChatSponsorshipsGiftPurchaseAnnouncementRenderer,liveChatSponsorshipsGiftRedemptionAnnouncementRenderer)))";
  static readonly Uri Filtered = new Uri(ChatUrl + "&fields=" + Uri.EscapeDataString(ChatFields));
  static readonly Uri Full = new Uri(ChatUrl);
  internal bool UseProjection { get; private set; } = true;
  readonly YouTubeHttp http;
  string version;
  string signalConfig,
    expectedTopic;
  ChatPush push;
  internal string SignalFailure => push?.Failure;
  internal bool PushReady => push?.Ready == true;
  internal int Wakeups => push?.Wakeups ?? 0;

  public YouTubeApi()
    : this(new YouTubeHttp()) { }

  internal YouTubeApi(HttpMessageHandler handler)
    : this(new YouTubeHttp(handler)) { }

  private YouTubeApi(YouTubeHttp web) => http = web;

  public void Dispose()
  {
    push?.Dispose();
    http.Dispose();
  }

  internal Task WaitAsync(YouTubePage page, CancellationToken cancel)
  {
    if (string.IsNullOrEmpty(signalConfig) || page.Topic != expectedTopic)
      return Task.Delay(ChatPush.TimeoutMs(page.IntervalMs, false), cancel);
    push ??= new ChatPush(http, signalConfig, page.Topic);
    return push.WaitAsync(page.IntervalMs, cancel);
  }

  public async Task<string> ResolveAsync(string videoId, CancellationToken cancel)
  {
    if (!YouTubeInput.IsVideoId(videoId))
      throw new YouTubeFailure(ConnectionState.NotFound);
    using var request = new HttpRequestMessage(
      HttpMethod.Get,
      Origin + "/live_chat?v=" + videoId + "&is_popout=1&hl=en"
    );
    var initial = await http.SendStream(request, WebChatStartReader.ReadAsync, cancel).ConfigureAwait(false);
    version = initial.Version;
    string topic = "chat~" + videoId;
    if (expectedTopic != topic || signalConfig != initial.SignalConfig)
    {
      push?.Dispose();
      push = null;
    }
    signalConfig = initial.SignalConfig;
    expectedTopic = topic;
    return initial.Token;
  }

  public async Task<YouTubePage> ReadAsync(string chatId, string pageToken, CancellationToken cancel)
  {
    string token = string.IsNullOrEmpty(pageToken) ? chatId : pageToken;
    if (version == null || !ContinuationReader.IsToken(token))
      throw new YouTubeFailure(ConnectionState.WebChanged);
    var payload = new
    {
      context = new
      {
        client = new
        {
          clientName = "WEB",
          clientVersion = version,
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
        return await http.Send(request, YouTubePageParser.Parse, cancel).ConfigureAwait(false);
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
