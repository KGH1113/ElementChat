using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.YouTube.Web;
using Newtonsoft.Json.Linq;

namespace ElementChat.YouTube.LiveChat;

// A WebChannel subscription only wakes the existing reader. It never supplies
// message content. At most one wake can be pending during an HTTP request.
internal sealed class ChatPush : IDisposable
{
  const string Origin = "https://signaler-pa.youtube.com/punctual/";
  const string Channel = Origin + "multi-watch/channel?VER=8";
  readonly HttpClient http;
  readonly string config,
    topic;
  readonly SemaphoreSlim signal = new(0, 1);
  readonly CancellationTokenSource stop = new();
  readonly Task loop;
  volatile bool ready;
  int wakeups,
    disposed;
  public bool Ready => ready;
  public int Wakeups => Volatile.Read(ref wakeups);
  internal Task Completion => loop;
  internal string Failure { get; private set; }

  public ChatPush(HttpClient http, string config, string topic, Func<int, CancellationToken, Task> retryDelay = null)
  {
    this.http = http;
    this.config = config;
    this.topic = topic;
    loop = Listen(stop.Token, retryDelay ?? Task.Delay);
  }

  // When notifications are unavailable, a push-only timeout (often two
  // minutes) would make an otherwise healthy chat appear frozen.
  internal static int TimeoutMs(int interval, bool listening) =>
    // A healthy socket can still miss individual notifications. Bound the
    // silent interval as well as recovery while the push socket reconnects.
    Math.Min(interval, listening ? 4000 : 2500);

  internal async Task WaitAsync(int interval, CancellationToken cancel)
  {
    // Allow bursts to settle and cap request rate, even if the channel is noisy.
    const int floor = 400;
    await Task.Delay(floor, cancel).ConfigureAwait(false);
    if (await signal.WaitAsync(Math.Max(0, TimeoutMs(interval, ready) - floor), cancel).ConfigureAwait(false) && ready)
      Interlocked.Increment(ref wakeups);
  }

  public void Dispose()
  {
    if (Interlocked.Exchange(ref disposed, 1) != 0)
      return;
    stop.Cancel();
    _ = loop.ContinueWith(_ => stop.Dispose(), TaskScheduler.Default);
  }

  async Task Listen(CancellationToken cancel, Func<int, CancellationToken, Task> retryDelay)
  {
    int retry = 2000;
    while (!cancel.IsCancellationRequested)
    {
      int minimum = 0;
      try
      {
        await Subscribe(cancel).ConfigureAwait(false);
      }
      catch (OperationCanceledException) when (cancel.IsCancellationRequested)
      {
        return;
      }
      catch (Exception ex)
      {
        // Never propagate a URL or data from the channel to the log.
        Failure = ex is ChannelError err ? err.Stage : ex.GetType().Name;
        if (ex is ChannelError status)
        {
          if (status.Terminal)
            return;
          minimum = status.PauseMs;
        }
      }
      finally
      {
        if (ready)
        {
          retry = 2000;
          ready = false;
          // A reader may already be waiting on a long push interval. Resume
          // it once on a lost subscription, then use the polling fallback.
          if (!cancel.IsCancellationRequested && signal.CurrentCount == 0)
            signal.Release();
        }
      }
      try
      {
        // The notification service and chat pages use different hosts. Let
        // the reader continue on its fallback while this subscription rests.
        await retryDelay(Math.Max(retry, minimum), cancel).ConfigureAwait(false);
      }
      catch (OperationCanceledException)
      {
        return;
      }
      retry = Math.Min(60000, retry * 2);
    }
  }

  static string Escape(string value) => Uri.EscapeDataString(value);

  static string Nonce() => Guid.NewGuid().ToString("N").Substring(0, 12);

  static HttpRequestMessage Request(HttpMethod method, string url)
  {
    var request = new HttpRequestMessage(method, url);
    request.Headers.TryAddWithoutValidation("Origin", "https://www.youtube.com");
    request.Headers.Referrer = new Uri("https://www.youtube.com/");
    return request;
  }

  sealed class ChannelError : Exception
  {
    public readonly string Stage;
    public readonly bool Terminal;
    public readonly int PauseMs;

    public ChannelError(string stage, HttpResponseMessage response)
    {
      int status = (int)response.StatusCode;
      Stage = stage + " " + status;
      Terminal = status is 401 or 403 or 404;
      int retry = YouTubeHttp.RetryAfterMs(response);
      PauseMs = status == 429 ? Math.Max(60000, retry) : retry;
    }
  }

  async Task<string> Post(string stage, string url, string content, bool form, CancellationToken cancel)
  {
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
    timeout.CancelAfter(12000);
    using var request = Request(HttpMethod.Post, url);
    request.Content = new StringContent(
      content,
      Encoding.UTF8,
      form ? "application/x-www-form-urlencoded" : "application/json+protobuf"
    );
    if (form)
      request.Headers.TryAddWithoutValidation("X-WebChannel-Content-Type", "application/json+protobuf");
    using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
      .ConfigureAwait(false);
    if (!response.IsSuccessStatusCode)
      throw new ChannelError(stage, response);
    return await YouTubeHttp.ReadBoundedAsync(response, 65536, r => r.ReadToEnd(), timeout.Token).ConfigureAwait(false)
      ?? throw new InvalidDataException();
  }

  async Task Subscribe(CancellationToken cancel)
  {
    // This is the fixed name of the public live chat protocol, shared by all viewers.
    const string client = "youtube_live_chat_web";
    string descriptor = "null,null,null,[9,5],null,[[\"" + client + "\"],[1],[[[\"" + topic + "\"]]]]";
    string reply = await Post(
        "choose",
        Origin + "v1/chooseServer?key=" + config,
        "[[" + descriptor + "],null,null,0,0]",
        false,
        cancel
      )
      .ConfigureAwait(false);
    string session = (string)JArray.Parse(reply)[0];
    if (string.IsNullOrEmpty(session) || session.Length > 2048)
      throw new InvalidDataException();
    string url = Channel + "&gsessionid=" + Escape(session) + "&key=" + config;
    string body = "count=1&ofs=0&req0___data__=" + Escape("[[[1,[" + descriptor + ",null,null,1],null,1]]]");
    string hello = await Post(
        "open",
        url + "&RID=" + (Environment.TickCount & 65535) + "&CVER=22&zx=" + Nonce() + "&t=1",
        body,
        true,
        cancel
      )
      .ConfigureAwait(false);
    int begin = hello.IndexOf('\n') + 1;
    int end = hello.IndexOf('\n', begin);
    var welcome = JArray.Parse(end < 0 ? hello.Substring(begin) : hello.Substring(begin, end - begin));
    if ((string)welcome[0]?[1]?[0] != "c")
      throw new InvalidDataException();
    string sid = (string)welcome[0][1][1];
    if (string.IsNullOrEmpty(sid) || sid.Length > 1024)
      throw new InvalidDataException();
    string back = url + "&RID=rpc&SID=" + Escape(sid) + "&CI=0&TYPE=xmlhttp&t=1";
    var frames = new PushFrames();
    char[] buffer = new char[4096];
    while (!cancel.IsCancellationRequested)
    {
      using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
      timeout.CancelAfter(45000);
      using var request = Request(HttpMethod.Get, back + "&AID=" + frames.Ack + "&zx=" + Nonce());
      using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
        .ConfigureAwait(false);
      if (!response.IsSuccessStatusCode)
        throw new ChannelError("read", response);
      using var registration = YouTubeHttp.AbortOnCancel(response, timeout.Token);
      using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
      using var reader = new StreamReader(stream, Encoding.UTF8, false, 4096);
      bool received = false;
      while (true)
      {
        int count = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
        if (count == 0)
          break;
        long previous = frames.Ack;
        bool changed = frames.Feed(buffer, count);
        if (frames.Ack != previous)
        {
          timeout.CancelAfter(45000);
          received = true;
        }
        // A partial envelope or a noop alone cannot prove this topic works.
        if (!changed)
          continue;
        Failure = null;
        ready = true;
        if (signal.CurrentCount == 0)
          signal.Release();
      }
      if (!received || !frames.Complete)
        throw new EndOfStreamException();
      await Task.Delay(150, cancel).ConfigureAwait(false);
    }
  }
}
