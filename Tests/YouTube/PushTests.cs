using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.YouTube.LiveChat;
using ElementChat.YouTube.Web;

namespace ElementChat.Tests.YouTube;

internal static class PushTests
{
  private const string Notice = "[[3,[[[[\"1\",[null,[[[null,\"event\"]]]]]]]]]]";

  private static string Frame(string body) => body.Length + "\n" + body;

  private static void Check(bool ok)
  {
    if (!ok)
      throw new Exception("Push channel invariant failed");
  }

  private sealed class Channel : HttpMessageHandler
  {
    public int Requests;
    public int LimitAt,
      RetrySeconds;
    public HttpStatusCode Limit;
    private int _step;
    public bool Deny;
    public bool Heartbeat;
    public TaskCompletionSource Drop;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
      Check(request.RequestUri.Host == "signaler-pa.youtube.com" && !request.Headers.Contains("Cookie"));
      Requests++;
      if (Deny)
        return new HttpResponseMessage(HttpStatusCode.Forbidden);
      if (Requests == LimitAt)
      {
        _step = 0;
        var response = new HttpResponseMessage(Limit);
        if (RetrySeconds > 0)
          response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(
            TimeSpan.FromSeconds(RetrySeconds)
          );
        return response;
      }
      if (++_step > 3)
      {
        if (Drop != null)
        {
          await Drop.Task.WaitAsync(token);
          return new HttpResponseMessage(HttpStatusCode.Forbidden);
        }
        await Task.Delay(-1, token);
      }
      string body = _step switch
      {
        1 => "[\"session\"]",
        2 => Frame("[[0,[\"c\",\"sid\",\"\",8,15,30000]]]"),
        _ => Heartbeat ? Frame("[[1,[\"noop\"]]]") : Frame(Notice) + Frame(Notice.Replace("[[3", "[[4")),
      };
      return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
    }
  }

  private static async Task ResumeAfterLimit(int stage, HttpStatusCode status, int seconds, int expectedMs, bool cancel)
  {
    using var deadline = new CancellationTokenSource(6000);
    var paused = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    Task Pause(int ms, CancellationToken token)
    {
      paused.SetResult(ms);
      return resume.Task.WaitAsync(token);
    }
    var channel = new Channel
    {
      LimitAt = stage,
      RetrySeconds = seconds,
      Limit = status,
    };
    using var http = new YouTubeHttp(channel);
    using var push = new ChatPush(http, "test", "chat~abcdefghijk", Pause);
    int delay = await paused.Task.WaitAsync(deadline.Token);
    Check(delay == expectedMs && channel.Requests == stage && !push.Ready && push.Failure != null);
    if (!cancel)
    {
      // While the notification service rests, the page reader still wakes.
      await push.WaitAsync(410, deadline.Token);
      Check(push.Wakeups == 0 && channel.Requests == stage);
      resume.SetResult();
      await push.WaitAsync(30000, deadline.Token);
      Check(push.Ready && push.Failure == null && push.Wakeups == 1 && channel.Requests >= stage + 3);
    }
    push.Dispose();
    await push.Completion.WaitAsync(deadline.Token);
    Check(!push.Ready && (!cancel || channel.Requests == stage));
  }

  public static async Task Run()
  {
    Check(ChatPush.TimeoutMs(int.MaxValue, true) == 4000);
    Check(ChatPush.TimeoutMs(int.MaxValue, false) == 2500);
    Check(ChatPush.TimeoutMs(1200, true) == 1200 && ChatPush.TimeoutMs(1800, false) == 1800);
    var frames = new PushFrames();
    bool Send(string s) => frames.Feed(s.ToCharArray(), s.Length);
    Check(!Send(Frame("[[1,[\"noop\"]]]")) && frames.Ack == 1);
    string data = Frame(Notice);
    foreach (char c in data[..^1])
      Check(!Send(c.ToString()));
    Check(!frames.Complete && Send(data[^1].ToString()) && frames.Complete && frames.Ack == 3);
    Check(!Send(data));
    Check(!Send(Frame(Notice[..^1] + ",[4,[\"noop\"]]]")) && frames.Ack == 4);
    string spaced = Notice.Replace("[[3,", "[[ 5 , ").Replace(",", " ,\n ").Replace("[", "[ ");
    Check(Send(Frame(spaced)) && frames.Ack == 5);
    Check(!Send(Frame("[[6,[\"noop\",\"stop\",\"close\",\"[\\\"1\\\",[null,[\"]]]")) && frames.Ack == 6);
    Check(Send(Frame("[[7,[\"noop\"]]," + Notice[1..].Replace("[3,", "[8,"))) && frames.Ack == 8);
    foreach (string control in new[] { "stop", "close" })
    {
      try
      {
        string close = Frame("[[9,[ \"" + control + "\" ]]]");
        new PushFrames().Feed(close.ToCharArray(), close.Length);
        throw new Exception("Ignored closed subscription");
      }
      catch (EndOfStreamException) { }
    }
    Check(!Send(Frame(new string(' ', 4096))));
    try
    {
      Send("65537\n");
      throw new Exception("Unbounded frame");
    }
    catch (InvalidDataException) { }
    using var deadline = new CancellationTokenSource(5000);
    var handler = new Channel();
    using var http = new YouTubeHttp(handler);
    using var push = new ChatPush(http, "test", "chat~abcdefghijk");
    await push.WaitAsync(1000, deadline.Token);
    Check(push.Ready && push.Wakeups == 1);
    await push.WaitAsync(450, deadline.Token);
    Check(push.Wakeups == 1);
    push.Dispose();
    await push.Completion.WaitAsync(deadline.Token);
    Check(!push.Ready);
    var denied = new Channel { Deny = true };
    using var offline = new YouTubeHttp(denied);
    using var fallback = new ChatPush(offline, "test", "chat~abcdefghijk");
    await fallback.Completion.WaitAsync(deadline.Token);
    await fallback.WaitAsync(450, deadline.Token);
    Check(!fallback.Ready && fallback.Wakeups == 0 && denied.Requests == 1);
    using var heartbeat = new YouTubeHttp(new Channel { Heartbeat = true });
    using var quiet = new ChatPush(heartbeat, "test", "chat~abcdefghijk");
    await quiet.WaitAsync(450, deadline.Token);
    Check(!quiet.Ready && quiet.Wakeups == 0);

    var drop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    using var intermittent = new YouTubeHttp(new Channel { Drop = drop });
    using var lost = new ChatPush(intermittent, "test", "chat~abcdefghijk");
    await lost.WaitAsync(30000, deadline.Token);
    Check(lost.Ready && lost.Wakeups == 1);
    Task longWait = lost.WaitAsync(30000, deadline.Token);
    await Task.Delay(500, deadline.Token);
    Check(!longWait.IsCompleted);
    drop.SetResult();
    await longWait.WaitAsync(deadline.Token);
    Check(!lost.Ready && lost.Wakeups == 1);
    await ResumeAfterLimit(1, HttpStatusCode.TooManyRequests, 0, 60000, false);
    await ResumeAfterLimit(2, HttpStatusCode.ServiceUnavailable, 124, 124000, false);
    await ResumeAfterLimit(4, HttpStatusCode.TooManyRequests, 99, 99000, false);
    await ResumeAfterLimit(3, HttpStatusCode.TooManyRequests, 180, 180000, true);
    Console.WriteLine("PASS  Push framing, burst coalescing, 429/503 resubscription, cancellation and fallback");
  }
}
