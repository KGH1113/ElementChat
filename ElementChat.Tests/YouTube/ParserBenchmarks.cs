using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using ElementChat.Tests.Support;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.LiveChat;
using ElementChat.YouTube.Web;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.YouTube;

// Uses only generated data. Run via ELEMENT_CHAT_BENCHMARK=1 ./scripts/run.sh check.
internal static class ParserBenchmarks
{
  public static void Run()
  {
    bool report = Environment.GetEnvironmentVariable("ELEMENT_CHAT_BENCHMARK") == "1";
    // Read the live chat document in a large page without allocating a
    // second copy of the surrounding HTML, even during repeated handovers.
    var html = Encoding.UTF8.GetBytes(new string('a', 300000) + WebFixture.Html + new string('b', 200000));
    long allocated = Measure(
      "popout",
      () =>
      {
        using var response = new HttpResponseMessage { Content = new ByteArrayContent(html) };
        return WebChatStartReader.ReadAsync(response, default).GetAwaiter().GetResult().Token == "live" ? 1 : 0;
      },
      1,
      report ? 40 : 8,
      report
    );
    Check(allocated < 65536, "Reading the popout allocated " + allocated + " bytes per 500 KB document");
    string idle =
      "{\"continuationContents\":{\"liveChatContinuation\":{\"continuations\":[{\"invalidationContinuationData\":{\"continuation\":\"next\",\"timeoutMs\":10000,\"invalidationId\":{\"topic\":\"chat~abcdefghijk\"}}}]}}}";
    long idleBytes = MeasureResponse("HTTP idle", idle, 0, report);
    Check(idleBytes < 3500, "Reading an idle chat response allocated " + idleBytes + " bytes");
    if (!report)
      return;
    string page = WebFixture.Page("안녕하세요!");
    string busy = page.Replace("\"안녕하세요!\"", "\"안녕하세요!\"},{\"emoji\":{\"shortcuts\":[\":wave:\"]}")
      .Replace("\"customThumbnail\":{}", "\"icon\":{\"iconType\":\"MODERATOR\"}");
    string directory = DirectoryTests.Listing();
    const string action =
      """{"addChatItemAction":{"item":{"liveChatTextMessageRenderer":{"id":"#","authorName":{"simpleText":"Luna"},"authorExternalChannelId":"viewer-id","authorBadges":[{"liveChatAuthorBadgeRenderer":{"customThumbnail":{}}}],"message":{"runs":[{"text":"안녕하세요!"}]}}}}}""";
    string burst = idle.Replace(
      "\"continuations\":",
      "\"actions\":["
        + string.Join(",", Enumerable.Range(0, 200).Select(id => action.Replace("#", id.ToString())))
        + "],\"continuations\":"
    );
    Measure("channel", () => ChannelDirectory.Parse(new StringReader(directory), DirectoryTests.Channel).Length, 2);
    Measure("idle", () => YouTubePageParser.Parse(new StringReader(idle)).Items.Count, 0);
    Measure("chat", () => YouTubePageParser.Parse(new StringReader(page)).Items.Count, 4);
    Measure("emoji", () => YouTubePageParser.Parse(new StringReader(busy)).Items.Count, 4);
    Measure("200 rows", () => YouTubePageParser.Parse(new StringReader(burst)).Items.Count, 200, 100);
    MeasureResponse("HTTP chat", page, 4);
    MeasureResponse("HTTP 200 rows", burst, 200);
  }

  private static long MeasureResponse(string label, string json, int expected, bool report = true)
  {
    byte[] data = Encoding.UTF8.GetBytes(json);
    return Measure(
      label,
      () =>
      {
        using var response = new HttpResponseMessage { Content = new ByteArrayContent(data) };
        var page = BoundedBody
          .ReadAsync(response, YouTubeHttp.MaxBodyBytes, YouTubePageParser.Parse, default)
          .GetAwaiter()
          .GetResult();
        return page.Items.Count;
      },
      expected,
      report ? (expected > 10 ? 100 : 1000) : 20,
      report
    );
  }

  private static long Measure(string name, Func<int> parse, int count, int iterations = 1000, bool report = true)
  {
    for (int i = 0; i < Math.Min(100, iterations); i++)
      Check(parse() == count, name + " fixture");
    var watch = new Stopwatch();
    long start = GC.GetAllocatedBytesForCurrentThread();
    watch.Restart();
    for (int i = 0; i < iterations; i++)
      parse();
    watch.Stop();
    long bytes = (GC.GetAllocatedBytesForCurrentThread() - start) / iterations;
    if (report)
      Console.WriteLine(
        $"Parse {name}: {bytes} B/page, {watch.Elapsed.TotalMilliseconds * 1000 / iterations:F2} us/page"
      );
    return bytes;
  }
}
