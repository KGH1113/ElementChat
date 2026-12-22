using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.LiveChat;
using ElementChat.YouTube.Web;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.YouTube;

// Diagnostic only. Request creation timestamps on public text messages.
// Never retain chat bodies, print identifiers, or ship this handler in the mod.
internal static class LiveLatencyTests
{
  private sealed class Timing : DelegatingHandler
  {
    public readonly List<long> RequestTimes = new(),
      Times = new(),
      ServerTimes = new();
    public int Pages,
      ClockMismatch;
    public bool WasPushed;
    public readonly List<long> WithPush = new(),
      ByTimer = new();
    private long _latestUs;

    public Timing()
      : base(
        new HttpClientHandler
        {
          UseCookies = false,
          AllowAutoRedirect = false,
          AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
        }
      ) { }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
      var address = request.RequestUri;
      if (address.AbsolutePath != "/youtubei/v1/live_chat/get_live_chat")
        return await base.SendAsync(request, cancel);
      request.RequestUri = new Uri(
        address.AbsoluteUri.Replace("authorExternalChannelId", "authorExternalChannelId%2CtimestampUsec")
      );
      long start = Stopwatch.GetTimestamp();
      var response = await base.SendAsync(request, cancel);
      if (!response.IsSuccessStatusCode)
        return response;
      try
      {
        await response.Content.LoadIntoBufferAsync(YouTubeHttp.MaxBodyBytes).WaitAsync(cancel);
        long arrived = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var elapsed = Stopwatch.GetElapsedTime(start);
        long server = response.Headers.Date?.ToUnixTimeMilliseconds() ?? 0;
        bool initial = Pages++ == 0;
        if (!initial)
        {
          RequestTimes.Add((long)elapsed.TotalMilliseconds);
          if (server == 0 || Math.Abs(arrived - server) > 2000)
            ClockMismatch++;
        }
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancel));
        if (
          json.RootElement.TryGetProperty("continuationContents", out var cc)
          && cc.TryGetProperty("liveChatContinuation", out var chat)
          && chat.TryGetProperty("actions", out var actions)
          && actions.ValueKind == JsonValueKind.Array
        )
          foreach (var action in actions.EnumerateArray())
          {
            if (
              !action.TryGetProperty("addChatItemAction", out var add)
              || !add.TryGetProperty("item", out var item)
              || !item.TryGetProperty("liveChatTextMessageRenderer", out var line)
              || !line.TryGetProperty("timestampUsec", out var raw)
              || !long.TryParse(raw.ToString(), out long us)
            )
              continue;
            long created = us / 1000;
            // Count only times newer than the preceding high-water mark.
            // The initial history is skipped entirely.
            if (us <= _latestUs)
              continue;
            _latestUs = us;
            if (initial)
              continue;
            if (server > 0)
              ServerTimes.Add(server - created);
            if (server > 0 && Math.Abs(arrived - server) <= 2000)
            {
              Times.Add(arrived - created);
              (WasPushed ? WithPush : ByTimer).Add(arrived - created);
            }
          }
        return response;
      }
      catch
      {
        response.Dispose();
        throw;
      }
    }
  }

  private static void Report(string label, List<long> times)
  {
    if (times.Count == 0)
      return;
    times.Sort();
    long At(double p) => times[(int)Math.Ceiling(times.Count * p) - 1];
    Console.WriteLine($"Latency {label}: n={times.Count}, p50={At(.5)} ms, p95={At(.95)} ms, max={times[^1]} ms");
  }

  public static async Task Run()
  {
    var source = Environment.GetEnvironmentVariable("ELEMENT_CHAT_LATENCY_STREAM");
    if (string.IsNullOrEmpty(source))
      return;
    int seconds = int.TryParse(Environment.GetEnvironmentVariable("ELEMENT_CHAT_LATENCY_SECONDS"), out var n)
      ? Math.Clamp(n, 30, 1800)
      : 180;
    var video = YouTubeInput.VideoId(source);
    if (video == null)
    {
      using var directory = new ChannelDirectory(source);
      var live = await directory.LiveAsync(default);
      Check(live.Length != 0, "No public broadcasts for latency test");
      video = live[0];
    }
    var timing = new Timing();
    using var api = new YouTubeApi(timing);
    var initial = await api.ResolveAsync(video, default);
    var page = await api.ReadAsync(initial, null, default);
    Check(page.HasContinuation, "Test stream needs live chat");
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
    try
    {
      while (page.HasContinuation)
      {
        int wakes = api.Wakeups;
        await api.WaitAsync(page, Task.Delay, deadline.Token);
        timing.WasPushed = api.Wakeups > wakes;
        page = await api.ReadAsync(initial, page.NextToken, deadline.Token);
      }
    }
    catch (OperationCanceledException) when (deadline.IsCancellationRequested) { }
    Console.WriteLine(
      $"Latency monitor: {timing.Pages} pages, {api.Wakeups} push wakeups, {timing.ClockMismatch} clock mismatches, projected={api.UseProjection}"
    );
    Report("continuation request to body", timing.RequestTimes);
    Report("creation to local receipt", timing.Times);
    Report("notification-triggered messages", timing.WithPush);
    Report("timer-triggered messages", timing.ByTimer);
    Report("creation to server Date (whole seconds)", timing.ServerTimes);
    Check(timing.Pages > 1 && api.Wakeups > 0, "No push sample in this window");
  }
}
