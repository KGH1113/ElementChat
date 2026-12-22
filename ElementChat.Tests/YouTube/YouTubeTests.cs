using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.Tests.Support;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.LiveChat;
using ElementChat.YouTube.Web;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.YouTube;

internal static class YouTubeTests
{
  private const string Video = "abcDEF12345";

  private sealed class Fake : HttpMessageHandler
  {
    public int Count;
    public int Status = 200;
    public string Html = WebFixture.Html;
    public string Body = WebFixture.Page("안녕");
    public string Sent;
    public Uri Address;
    public bool Credentials;
    public bool RejectSelector;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken token)
    {
      Count++;
      Address = r.RequestUri;
      Credentials |=
        r.Headers.Authorization != null
        || r.Headers.Contains("Cookie")
        || r.Headers.Contains("X-Goog-Api-Key")
        || Address.Query.Contains("key=");
      Sent = r.Content == null ? null : await r.Content.ReadAsStringAsync(token);
      int status = RejectSelector && Address.Query.Contains("fields=") ? 400 : Status;
      return new HttpResponseMessage((HttpStatusCode)status)
      {
        Content = new StringContent(Sent == null ? Html : Body),
      };
    }
  }

  private static void Expect(ConnectionState reason, Action run)
  {
    try
    {
      run();
    }
    catch (YouTubeFailure ex) when (ex.Reason == reason)
    {
      return;
    }
    throw new Exception("Expected " + reason);
  }

  public static void Run()
  {
    var fake = new Fake();
    using var api = new YouTubeApi(fake);
    string Start(string id = Video) => api.ResolveAsync(id, default).GetAwaiter().GetResult();
    YouTubePage Read(string token = null) => api.ReadAsync("live", token, default).GetAwaiter().GetResult();
    Expect(ConnectionState.NotFound, () => Start("https://example.com"));
    Check(fake.Count == 0, "Validate IDs before networking");
    Check(
      Start() == "live" && fake.Address.Host == "www.youtube.com" && fake.Address.AbsolutePath == "/live_chat",
      "Select live instead of top chat"
    );
    var p = Read();
    Check(
      fake.Sent.Contains("\"continuation\":\"live\"") && fake.Sent.Contains("2.20261217.11.00"),
      "Web client request"
    );
    Check(p.NextToken == "page-two" && p.IntervalMs == 30000 && p.HasContinuation && p.Items.Count == 4, "Web page");
    Check(
      p.Items[1].Line.Role == ChatLine.Member && p.Items[1].Line.Text == "안녕" && p.Items[1].AuthorId == "viewer-id",
      "Member message"
    );
    Check(
      p.Items[2].DeletedId == "1" && p.Items[3].Line.Amount == "₩5,000" && p.Items[3].Line.Role == ChatLine.Paid,
      "Delete and paid"
    );
    // Split a four-byte code point at every possible boundary in both reader sizes.
    const string message = "🪐한글";
    string document = WebFixture.Page(message);
    int prefix = System.Text.Encoding.UTF8.GetByteCount(
      document.Substring(0, document.IndexOf(message, StringComparison.Ordinal))
    );
    foreach (int chunk in new[] { 128, 1024 })
    {
      for (int split = 1; split <= 3; split++)
      {
        int padding = (chunk - (prefix + split) % chunk) % chunk;
        fake.Body = new string(' ', padding + (chunk == 1024 ? 8192 : 0)) + document;
        Check(Read().Items[1].Line.Text == message, $"UTF-8 chat at {chunk}-byte boundary, split {split}");
      }
    }
    foreach (var value in new[] { "2147483647", "\"2000000000\"" })
    {
      fake.Body = WebFixture.Page("ok").Replace("120000", value);
      Check(Read().IntervalMs == YouTubePage.MaxIntervalMs, "Long push interval bounded");
    }
    fake.Body = WebFixture.Page("ok").Replace("120000", "20");
    Check(Read().IntervalMs == 1000, "Poll floor");
    fake.Body = WebFixture.Page("ok");
    Check(api.UseProjection && fake.Address.Query.Contains("fields="), "Select displayed chat fields");
    fake.RejectSelector = true;
    int requests = fake.Count;
    Read(p.NextToken);
    Check(
      !api.UseProjection && fake.Count == requests + 2 && !fake.Address.Query.Contains("fields="),
      "Unsupported fields retry the same continuation without the selector"
    );
    Read(p.NextToken);
    Check(fake.Count == requests + 3, "Keep unfiltered mode for this chat");
    Check(
      !fake.Credentials
        && fake.Sent.Contains("page-two")
        && fake.Address.AbsolutePath == "/youtubei/v1/live_chat/get_live_chat",
      "Continue without keys or login"
    );
    fake.Body = WebFixture
      .Page("ok")
      .Replace("customThumbnail\":{}", "icon\":{\"iconType\":\"MODERATOR\"}")
      .Replace("removeChatItemAction", "markChatItemsByAuthorAsDeletedAction")
      .Replace("targetItemId", "externalChannelId")
      .Replace("\"ok\"", "\"ok\"},{\"emoji\":{\"shortcuts\":[\":wave:\"]}");
    p = Read();
    Check(
      p.Items[1].Line.Role == ChatLine.Moderator
        && p.Items[1].Line.Text == "ok:wave:"
        && p.Items[2].BannedAuthorId == "1",
      "Role, emoji and moderation"
    );
    fake.Body = "{\"continuationContents\":{\"liveChatContinuation\":{\"actions\":[]}}}";
    Check(!Read().HasContinuation, "A cursorless page needs confirmation");
    fake.Body = WebFixture.Page("ok").Replace("\"ok\"", "\"ok\"},{\"text\":\"" + new string('한', 65000) + "\"");
    Check(Read().Items[1].Line.Text == "ok" + new string('한', 238), "Oversized second run stays bounded");
    fake.Body = WebFixture
      .Page(new string('a', 239))
      .Replace(new string('a', 239), new string('a', 239) + "\"},{\"text\":\"🙂 and more");
    Check(Read().Items[1].Line.Text == new string('a', 239), "A truncated emoji leaves no unpaired surrogate");
    fake.Body = fake.Body.Substring(0, fake.Body.Length - 1);
    Expect(ConnectionState.WebChanged, () => Read());
    CheckRetryAfter();
    CheckStartupBuffer();
    fake.Html = WebFixture.Html[..WebFixture.Html.IndexOf(";</script>", StringComparison.Ordinal)].TrimEnd('}');
    Expect(ConnectionState.WebChanged, () => Start());
    fake.Html = "Please sign in at accounts.google.com";
    Expect(ConnectionState.Forbidden, () => Start());
    fake.Html = WebFixture
      .Html.Replace("\"title\":\"Live chat\",", "")
      .Replace("\"continuation\":\"live\"}}", "\"continuation\":\"live\"}},\"title\":\"실시간 채팅\"");
    Check(Start() == "live", "Live filter cursor can come before its title");
    fake.Html = WebFixture.Html.Replace("Live chat", "other");
    Check(Start() == "top", "Continue when the page does not offer a filter");
    fake.Body = "{}";
    Expect(ConnectionState.WebChanged, () => Read());
    fake.Body = new string(' ', YouTubeHttp.MaxBodyBytes + 1);
    Expect(ConnectionState.WebChanged, () => Read());
    fake.Html = "window[\"ytInitialData\"] = {\"contents\":{\"messageRenderer\":{}}};";
    Expect(ConnectionState.Disabled, () => Start());
    fake.Html = "unknown";
    Expect(ConnectionState.WebChanged, () => Start());
    fake.Status = 302;
    Expect(ConnectionState.Forbidden, () => Start());
    fake.Status = 429;
    Expect(ConnectionState.RateLimited, () => Start());
    fake.Status = 408;
    Expect(ConnectionState.NetworkError, () => Start());
    fake.Status = 502;
    Expect(ConnectionState.NetworkError, () => Start());
    try
    {
      api.ResolveAsync(Video, new CancellationToken(true)).GetAwaiter().GetResult();
      throw new Exception("Cancellation ignored");
    }
    catch (OperationCanceledException) { }
    string link = Environment.GetEnvironmentVariable("ELEMENT_CHAT_TEST_STREAM");
    if (!string.IsNullOrEmpty(link))
      CheckStream(link).GetAwaiter().GetResult();
  }

  private static void CheckRetryAfter()
  {
    using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
    var clock = new DateTimeOffset(2026, 1, 1, 3, 0, 0, TimeSpan.Zero);
    response.Headers.Date = clock;
    response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(clock.AddSeconds(122));
    Check(ResponseStatus.Failure(response).RetryAfterMs == 122000, "Use server time for HTTP-date cooldowns");
    response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(183));
    response.StatusCode = HttpStatusCode.ServiceUnavailable;
    var paused = ResponseStatus.Failure(response);
    Check(
      paused.Reason == ConnectionState.RateLimited && paused.RetryAfterMs == 183000,
      "Service cooldown also applies to temporarily unavailable chat"
    );
    response.Headers.RetryAfter = null;
    Check(ResponseStatus.Failure(response).Reason == ConnectionState.NetworkError, "Ordinary 503 remains transient");
    response.StatusCode = HttpStatusCode.RequestTimeout;
    Check(ResponseStatus.Failure(response).Reason == ConnectionState.NetworkError, "A 408 remains transient");
  }

  private static void CheckStartupBuffer()
  {
    const string signal = "fixture_signal_only_0123456789";
    const string configuration = "\"LIVE_CHAT_BASE_TANGO_CONFIG\":{\"apiKey\":\"" + signal + "\"}";
    foreach (
      var assignment in new[]
      {
        "window[\"ytInitialData\"]",
        "window['ytInitialData']",
        "var ytInitialData",
        "ytInitialData",
      }
    )
    {
      string prefix = "ytInitialData is not a variable here. \"INNERTUBE_CLIENT_VERSION\"" + new string('한', 32000);
      string page =
        prefix
        + WebFixture
          .Html.Replace("window[\"ytInitialData\"]", assignment)
          .Replace(" = {", " = \n {")
          .Replace("Live chat", "LiVe ChAt")
        + configuration;
      using var response = new HttpResponseMessage { Content = new StringContent(page) };
      var actual = WebChatStartReader.ReadAsync(response, default).GetAwaiter().GetResult();
      Check(
        actual.Token == "live" && actual.Version == "2.20261217.11.00" && actual.SignalConfig == signal,
        "Multibyte prefix, false markers and trailing configuration"
      );
    }
  }

  // Optional online smoke test. Never print messages, IDs, tokens or names.
  private static async Task CheckStream(string link)
  {
    using var api = new YouTubeApi();
    var initial = await api.ResolveAsync(YouTubeInput.VideoId(link), default);
    var page = await api.ReadAsync(initial, null, default);
    Check(page.HasContinuation && page.Items.Any(x => x.Line != null), "Public live messages");
    Console.WriteLine($"Received {page.Items.Count} public chat events. Next poll in {page.IntervalMs} ms.");
    var timer = System.Diagnostics.Stopwatch.StartNew();
    await api.WaitAsync(page, Task.Delay, default);
    Console.WriteLine(
      $"Push ready={api.PushReady}, wakeups={api.Wakeups}, delay={timer.ElapsedMilliseconds} ms, error={api.SignalFailure}"
    );
    Check(api.Wakeups > 0, "No push before timeout");
    var next = await api.ReadAsync(initial, page.NextToken, default);
    Check(next.HasContinuation, "Continuation");
    int events = next.Items.Count;
    int batches = 1;
    while (timer.ElapsedMilliseconds < 35000)
    {
      await api.WaitAsync(next, Task.Delay, default);
      next = await api.ReadAsync(initial, next.NextToken, default);
      Check(next.HasContinuation, "Live continuation");
      events += next.Items.Count;
      batches++;
    }
    Console.WriteLine(
      $"Public chat over {timer.ElapsedMilliseconds} ms: {api.Wakeups} wakes, {batches} batches, {events} events"
    );
    Check(api.Wakeups > 1 && events > 0, "Sustained public chat push");
    Console.WriteLine("PASS public chat without credentials");
  }
}
