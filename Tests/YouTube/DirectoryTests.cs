using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.Tests.Support;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.LiveChat;
using ElementChat.YouTube.Web;
using Newtonsoft.Json;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.YouTube;

internal static class DirectoryTests
{
  internal const string Channel = FollowFixture.Channel;

  internal static string Listing(string title = "Live", string id = Channel)
  {
    object Card(string contentId, string style) =>
      new
      {
        richItemRenderer = new
        {
          content = new
          {
            lockupViewModel = new
            {
              contentId,
              contentImage = new
              {
                thumbnailViewModel = new
                {
                  overlays = new[]
                  {
                    new
                    {
                      thumbnailBottomOverlayViewModel = new
                      {
                        badges = new[]
                        {
                          new
                          {
                            thumbnailBadgeViewModel = new { badgeStyle = "THUMBNAIL_OVERLAY_BADGE_STYLE_" + style },
                          },
                        },
                      },
                    },
                  },
                },
              },
            },
          },
        },
      };
    object Legacy(string videoId, string style) =>
      new
      {
        richItemRenderer = new
        {
          content = new
          {
            videoRenderer = new { videoId, badges = new[] { new { metadataBadgeRenderer = new { style } } } },
          },
        },
      };
    object Tab(string name, bool selected, params object[] contents) =>
      new
      {
        tabRenderer = new
        {
          title = name,
          selected,
          content = new { richGridRenderer = new { contents } },
        },
      };
    return JsonConvert.SerializeObject(
      new
      {
        metadata = new { channelMetadataRenderer = new { externalId = id } },
        contents = new
        {
          twoColumnBrowseResultsRenderer = new
          {
            tabs = new[]
            {
              Tab("Home", false, Card("foreign-aaa", "LIVE")),
              Tab(
                title,
                true,
                Card("upcoming-aa", "UPCOMING"),
                Card("archived-aa", "DEFAULT"),
                Card("not-video", "LIVE"),
                Card("current-aaa", "LIVE"),
                Card("current-aaa", "LIVE"),
                Legacy("classic-aaa", "BADGE_STYLE_TYPE_LIVE_NOW"),
                Legacy("archive-aaa", "BADGE_STYLE_TYPE_VERIFIED")
              ),
            },
          },
        },
      }
    );
  }

  sealed class DirectoryHandler : HttpMessageHandler
  {
    internal int Requests;
    internal Uri Redirect;
    internal string Page;
    internal HttpStatusCode? RejectFilter;
    internal int WideRequests;
    internal Stream Source;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
      Requests++;
      Check(
        request.RequestUri.Host == "www.youtube.com" && request.RequestUri.Scheme == "https",
        "fixed directory origin"
      );
      Check(!request.Headers.Contains("Cookie"), "no sign-in for public channel");
      if (Requests == 1 && Redirect != null)
      {
        var response = new HttpResponseMessage(HttpStatusCode.Redirect);
        response.Headers.Location = Redirect;
        return response;
      }
      if (request.Method == HttpMethod.Get)
      {
        Check(request.RequestUri.AbsolutePath.EndsWith("/streams"), "streams path");
        var html = new string(' ', 32762) + "\"INNERTUBE_CLIENT_VERSION\":\"2.test\"";
        html = html.PadRight(65480) + "\"channelMetadataRenderer\":{";
        html = html.PadRight(65534) + "\"externalId\":\"" + Channel + "\"}";
        Source = new MemoryStream(Encoding.UTF8.GetBytes(Page ?? html));
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(Source) };
      }
      Check(request.RequestUri.AbsolutePath == "/youtubei/v1/browse", "channel probe");
      if (!request.RequestUri.Query.Contains("fields="))
      {
        Check(RejectFilter == HttpStatusCode.BadRequest, "Use small requests unless projection was rejected");
        WideRequests++;
      }
      else if (RejectFilter is HttpStatusCode rejected)
        return new HttpResponseMessage(rejected);
      string body = await request.Content.ReadAsStringAsync(cancel);
      Check(body.Contains(Channel) && body.Contains("2.test"), "use canonical id and web client");
      return new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(Listing(), Encoding.UTF8, "application/json"),
      };
    }
  }

  static void PageScan()
  {
    static void Scan(ChannelPage page, string text)
    {
      var bytes = Encoding.ASCII.GetBytes(text);
      page.Scan(bytes, bytes.Length);
    }
    var page = new ChannelPage();
    Scan(page, "\"channelMetadataRenderer\":{");
    Check(page.Id == null && !page.Complete, "Metadata alone names no channel");
    Scan(page, "\"externalId\":\"" + Channel + "\"");
    Check(page.Id == Channel && !page.Complete, "The ID may follow its metadata in a later read");
    Scan(page, "\"INNERTUBE_CLIENT_VERSION\":\"2.test\"");
    Check(page.Complete && page.Version == "2.test", "Both values complete the page");
    var unrelated = new ChannelPage();
    Scan(unrelated, "\"externalId\":\"" + Channel + "\"");
    Check(unrelated.Id == null, "An ID outside the metadata is not the channel's");
  }

  internal static async Task Run()
  {
    PageScan();
    var handler = new DirectoryHandler { Redirect = new Uri("https://www.youtube.com/@moved/streams") };
    using var directory = new ChannelDirectory("@sample", new YouTubeHttp(handler));
    Check(
      string.Join(",", await directory.LiveAsync(default)) == "current-aaa,classic-aaa",
      "select live broadcast IDs only"
    );
    Check((await directory.LiveAsync(default)).Length == 2 && handler.Requests == 4, "resolve once then browse");
    Check(ChannelDirectory.Parse(new StringReader(Listing("Home")), Channel).Length == 0, "no live tab");
    Check(ChannelDirectory.Parse(new StringReader(Listing("라이브")), Channel).Length == 2, "localized Live tab");
    var noFields = new DirectoryHandler { RejectFilter = HttpStatusCode.BadRequest };
    using var wide = new ChannelDirectory("@sample", new YouTubeHttp(noFields));
    Check(
      (await wide.LiveAsync(default)).Length == 2
        && (await wide.LiveAsync(default)).Length == 2
        && noFields.Requests == 4
        && noFields.WideRequests == 2,
      "Fallback once and keep the pinned client"
    );
    var busy = new DirectoryHandler { RejectFilter = HttpStatusCode.TooManyRequests };
    using var limited = new ChannelDirectory("@sample", new YouTubeHttp(busy));
    try
    {
      await limited.LiveAsync(default);
      throw new Exception("Ignored rate limit");
    }
    catch (YouTubeFailure ex) when (ex.Reason == ConnectionState.RateLimited) { }
    Check(busy.Requests == 2 && busy.WideRequests == 0, "No second request when throttled");
    try
    {
      ChannelDirectory.Parse(new StringReader(Listing(id: "UCzzzzzzzzzzzzzzzzzzzzzz")), Channel);
      throw new Exception("Switched to foreign channel");
    }
    catch (YouTubeFailure ex) when (ex.Reason == ConnectionState.WebChanged) { }
    string prefix =
      "\"INNERTUBE_CLIENT_VERSION\":\"2.test\" <script>{\"externalId\":\"UCzzzzzzzzzzzzzzzzzzzzzz\"}</script>";
    foreach (
      var markup in new[]
      {
        "<link rel=\"canonical\" href=\"https://www.youtube.com/channel/" + Channel + "\">",
        "<meta itemprop=\"identifier\" content=\"" + Channel + "\">",
      }
    )
    {
      var html = new DirectoryHandler { Page = prefix.PadRight(32760) + markup + new string(' ', 180000) };
      using var resolved = new ChannelDirectory("@sample", new YouTubeHttp(html));
      Check(
        (await resolved.LiveAsync(default)).Length == 2 && resolved.ChannelId == Channel,
        "Resolve the canonical channel across two reads, ignoring unrelated IDs"
      );
    }
    var mismatch = new DirectoryHandler
    {
      Page = prefix + "<meta itemprop=\"identifier\" content=\"UCzzzzzzzzzzzzzzzzzzzzzz\">",
    };
    using var pinned = new ChannelDirectory("channel/" + Channel, new YouTubeHttp(mismatch));
    try
    {
      await pinned.LiveAsync(default);
      throw new Exception("Followed a different channel");
    }
    catch (YouTubeFailure ex) when (ex.Reason == ConnectionState.NotFound) { }
    Check(mismatch.Requests == 1, "Pinned channel fails closed");

    var other = new DirectoryHandler { Redirect = new Uri("https://not-youtube.invalid/@sample/streams") };
    using var blocked = new ChannelDirectory("@sample", new YouTubeHttp(other));
    try
    {
      await blocked.LiveAsync(default);
      throw new Exception("Unsafe redirect");
    }
    catch (YouTubeFailure ex) when (ex.Reason == ConnectionState.Forbidden) { }
    Check(other.Requests == 1, "no external requests");
    Console.WriteLine("PASS  Public live tab, canonical channel, redirects, archived and upcoming filters");

    string offline = Environment.GetEnvironmentVariable("ELEMENT_CHAT_OFFLINE_CHANNEL");
    if (!string.IsNullOrEmpty(offline))
    {
      using var idle = new ChannelDirectory(offline);
      Check((await idle.LiveAsync(default)).Length == 0, "Choose a channel without an active broadcast");
      Check(YouTubeInput.IsChannelId(idle.ChannelId), "Resolve the channel before the next broadcast");
      using var restored = new ChannelDirectory("channel/" + idle.ChannelId);
      Check(
        (await restored.LiveAsync(default)).Length == 0 && restored.ChannelId == idle.ChannelId,
        "A cold restart on the saved channel keeps waiting, without selecting an archive"
      );
      Console.WriteLine("PASS  Offline public channel waits by handle and by restored channel ID");
    }

    string input = Environment.GetEnvironmentVariable("ELEMENT_CHAT_TEST_CHANNEL");
    if (string.IsNullOrEmpty(input))
      return;
    using var live = new ChannelDirectory(input);
    var first = await live.LiveAsync(default);
    var second = await live.LiveAsync(default);
    Check(first.Length > 0 && second.Length > 0, "online channel must be live");
    Console.WriteLine($"PASS  Public channel resolved {first.Length} broadcasts, refreshed {second.Length}");
    using var api = new YouTubeApi();
    var initial = await api.ResolveAsync(second[0], default);
    var page = await api.ReadAsync(initial, null, default);
    Check(page.HasContinuation, "online channel chat");
    Console.WriteLine(
      $"PASS  Selected channel chat with {page.Items.Count} events, filtered={api.UseProjection}, push topic={page.Topic != null}"
    );
  }
}
