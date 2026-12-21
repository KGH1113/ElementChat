using System;
using System.Buffers;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace ElementChat;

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
  internal const int MaxBodyBytes = 4 * 1024 * 1024;
  readonly HttpClient http;
  string version;
  string signalConfig,
    expectedTopic;
  ChatPush push;
  internal string SignalFailure => push?.Failure;
  internal bool PushReady => push?.Ready == true;
  internal int Wakeups => push?.Wakeups ?? 0;

  public YouTubeApi()
    : this(
      new HttpClientHandler
      {
        UseCookies = false,
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
      }
    ) { }

  internal YouTubeApi(HttpMessageHandler handler)
  {
    http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
    http.DefaultRequestHeaders.TryAddWithoutValidation(
      "User-Agent",
      "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/145.0.0.0 Safari/537.36"
    );
  }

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
    var initial = await SendStream(request, WebChatStart.ReadAsync, cancel).ConfigureAwait(false);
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
    if (version == null || !WebChatStart.Valid(token))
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
        return await Send(request, YouTubePage.ParsePage, cancel).ConfigureAwait(false);
      }
      catch (YouTubeFailure e) when (UseProjection && e.StatusCode == 400)
      {
        // A schema change can invalidate a fields selector. Retry the same
        // continuation once without it, then keep the full endpoint.
        UseProjection = false;
      }
    }
  }

  internal Task<T> Send<T>(
    HttpRequestMessage request,
    Func<TextReader, T> parse,
    CancellationToken cancel,
    int maxBytes = MaxBodyBytes
  )
    where T : class =>
    SendStream(request, (response, token) => ReadBoundedAsync(response, maxBytes, parse, token), cancel);

  internal async Task<T> SendStream<T>(
    HttpRequestMessage request,
    Func<HttpResponseMessage, CancellationToken, Task<T>> read,
    CancellationToken cancel,
    Func<Uri, T> redirect = null
  )
    where T : class
  {
    cancel.ThrowIfCancellationRequested();
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
    timeout.CancelAfter(TimeSpan.FromSeconds(20));
    try
    {
      using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
        .ConfigureAwait(false);
      int status = (int)response.StatusCode;
      if (redirect != null && (status is 301 or 302 or 303 or 307 or 308) && response.Headers.Location is Uri target)
        return redirect(target);
      if (!response.IsSuccessStatusCode)
        throw ResponseFailure(response);
      T result = await read(response, timeout.Token).ConfigureAwait(false);
      timeout.Token.ThrowIfCancellationRequested();
      return result ?? throw new YouTubeFailure(ConnectionState.WebChanged);
    }
    catch (Exception) when (timeout.IsCancellationRequested)
    {
      // Closing a Mono response may end a pending read with EOF or an I/O
      // exception. A cancelled session must never look like a broken page.
      cancel.ThrowIfCancellationRequested();
      throw new YouTubeFailure(ConnectionState.NetworkError);
    }
    catch (YouTubeFailure)
    {
      throw;
    }
    catch (JsonException)
    {
      throw new YouTubeFailure(ConnectionState.WebChanged);
    }
    catch (Exception)
    {
      cancel.ThrowIfCancellationRequested();
      throw new YouTubeFailure(ConnectionState.NetworkError);
    }
  }

  internal static int RetryAfterMs(HttpResponseMessage response)
  {
    var retry = response.Headers.RetryAfter;
    // Use the server's own clock when the delay is expressed as an HTTP date.
    TimeSpan? delay = retry?.Delta ?? (retry?.Date - (response.Headers.Date ?? DateTimeOffset.UtcNow));
    return (int)Math.Min(int.MaxValue, Math.Max(0, Math.Ceiling(delay.GetValueOrDefault().TotalMilliseconds)));
  }

  internal static YouTubeFailure ResponseFailure(HttpResponseMessage response)
  {
    int status = (int)response.StatusCode;
    int ms = RetryAfterMs(response);
    var state = status switch
    {
      404 => ConnectionState.NotFound,
      408 => ConnectionState.NetworkError,
      429 => ConnectionState.RateLimited,
      503 when ms > 0 => ConnectionState.RateLimited,
      400 => ConnectionState.WebChanged,
      >= 300 and < 500 => ConnectionState.Forbidden,
      _ => ConnectionState.NetworkError,
    };
    return new YouTubeFailure(state, status, ms);
  }

  // ResponseHeadersRead releases HttpClient's own cancellation hook after the
  // headers. Some Mono streams ignore a token once a socket read is in flight.
  internal static CancellationTokenRegistration AbortOnCancel(HttpResponseMessage response, CancellationToken cancel) =>
    cancel.Register(
      static state =>
      {
        try
        {
          ((HttpResponseMessage)state).Dispose();
        }
        catch (Exception)
        {
          // Teardown must not throw out of the cancellation timer callback.
        }
      },
      response
    );

  // Read directly into a rented buffer. Parsing text from that bounded buffer avoids
  // a second, page-sized UTF-16 string. Network reads remain cancellable on Mono.
  internal static Task<T> ReadBoundedAsync<T>(
    HttpResponseMessage response,
    int max,
    Func<TextReader, T> parse,
    CancellationToken cancel
  )
    where T : class => ReadBuffer(response, max, parse, null, cancel);

  internal static Task<T> ReadBoundedAsync<T>(
    HttpResponseMessage response,
    int max,
    Func<byte[], int, T> parse,
    CancellationToken cancel
  )
    where T : class => ReadBuffer(response, max, null, parse, cancel);

  // A parser borrows the buffer synchronously. Only the bytes actually read
  // belong to the response, and none of the buffer may escape the callback.
  static async Task<T> ReadBuffer<T>(
    HttpResponseMessage response,
    int max,
    Func<TextReader, T> text,
    Func<byte[], int, T> binary,
    CancellationToken cancel
  )
    where T : class
  {
    long? declared = response.Content.Headers.ContentLength;
    if (declared > max)
      return null;
    using var abort = AbortOnCancel(response, cancel);
    using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
    var pool = ArrayPool<byte>.Shared;
    byte[] bytes = pool.Rent(Math.Min(max, (int)(declared ?? 8192) + 1));
    int count = 0;
    try
    {
      while (true)
      {
        if (count == max)
        {
          // Distinguish an exact fit from an oversized chunked response.
          if (await stream.ReadAsync(new byte[1], 0, 1, cancel).ConfigureAwait(false) != 0)
            return null;
          break;
        }
        if (count == bytes.Length)
        {
          byte[] next = pool.Rent(Math.Min(max, count * 2));
          Buffer.BlockCopy(bytes, 0, next, 0, count);
          pool.Return(bytes, clearArray: true);
          bytes = next;
        }
        int read = await stream
          .ReadAsync(bytes, count, Math.Min(max, bytes.Length) - count, cancel)
          .ConfigureAwait(false);
        if (read == 0)
          break;
        count += read;
      }
      cancel.ThrowIfCancellationRequested();
      if (binary != null)
        return binary(bytes, count);
      using var buffer = new MemoryStream(bytes, 0, count, false);
      // The response is already in memory. Typical chat deltas need only
      // a small decoding buffer. Keep the usual size for large backlogs.
      using var reader = new StreamReader(buffer, Encoding.UTF8, false, count <= 8192 ? 128 : 1024);
      return text(reader);
    }
    finally
    {
      pool.Return(bytes, clearArray: true);
    }
  }
}
