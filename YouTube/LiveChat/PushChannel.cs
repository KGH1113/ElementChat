using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.YouTube.Web;
using Newtonsoft.Json.Linq;

namespace ElementChat.YouTube.LiveChat;

// The WebChannel protocol of one topic subscription.
internal sealed class PushChannel
{
  private const string Origin = "https://signaler-pa.youtube.com/punctual/";
  private const string Channel = Origin + "multi-watch/channel?VER=8";
  private readonly YouTubeHttp _http;
  private readonly string _config,
    _topic;

  public PushChannel(YouTubeHttp http, string config, string topic)
  {
    _http = http;
    _config = config;
    _topic = topic;
  }

  private static string Escape(string value) => Uri.EscapeDataString(value);

  private static string Nonce() => Guid.NewGuid().ToString("N").Substring(0, 12);

  private static HttpRequestMessage Request(HttpMethod method, string url)
  {
    var request = new HttpRequestMessage(method, url);
    request.Headers.TryAddWithoutValidation("Origin", "https://www.youtube.com");
    request.Headers.Referrer = new Uri("https://www.youtube.com/");
    return request;
  }

  private async Task<string> Post(string stage, string url, string content, bool form, CancellationToken cancel)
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
    using var response = await _http.Open(request, timeout.Token).ConfigureAwait(false);
    if (!response.IsSuccessStatusCode)
      throw new PushChannelError(stage, response);
    return await BoundedBody.ReadAsync(response, 65536, r => r.ReadToEnd(), timeout.Token).ConfigureAwait(false)
      ?? throw new InvalidDataException();
  }

  // Runs until the service drops the subscription, which it reports by throwing.
  // notice is called for every read that brought a new message.
  public async Task Listen(Action notice, CancellationToken cancel)
  {
    // This is the fixed name of the public live chat protocol, shared by all viewers.
    const string client = "youtube_live_chat_web";
    string descriptor = "null,null,null,[9,5],null,[[\"" + client + "\"],[1],[[[\"" + _topic + "\"]]]]";
    string reply = await Post(
        "choose",
        Origin + "v1/chooseServer?key=" + _config,
        "[[" + descriptor + "],null,null,0,0]",
        false,
        cancel
      )
      .ConfigureAwait(false);
    string session = (string)JArray.Parse(reply)[0];
    if (string.IsNullOrEmpty(session) || session.Length > 2048)
      throw new InvalidDataException();
    string url = Channel + "&gsessionid=" + Escape(session) + "&key=" + _config;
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
      using var response = await _http.Open(request, timeout.Token).ConfigureAwait(false);
      if (!response.IsSuccessStatusCode)
        throw new PushChannelError("read", response);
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
        notice();
      }
      if (!received || !frames.Complete)
        throw new EndOfStreamException();
      await Task.Delay(150, cancel).ConfigureAwait(false);
    }
  }
}
