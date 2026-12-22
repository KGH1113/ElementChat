using System;
using ElementChat.YouTube.Channels;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.YouTube;

internal static class ChannelInputTests
{
  private const string Id = "UCabcdefghijklmnopqrstuv";

  private static void Same(string input, string expected)
  {
    string actual = YouTubeInput.Channel(input);
    Check(actual == expected, $"Channel({input ?? "null"}) = {actual ?? "null"}, expected {expected ?? "null"}");
    if (actual != null)
      Check(YouTubeInput.Channel(actual) == actual, "Saved value round-trips: " + actual);
  }

  public static void Run()
  {
    VideoLinks();
    Parts();
    Same("@handle", "@handle");
    Same("  @Han.dle_-1  ", "@Han.dle_-1");
    Same("@하늘빛", "@하늘빛");
    Same("@" + "하늘빛".Normalize(System.Text.NormalizationForm.FormD), "@하늘빛");
    Same("@हिन्दी", "@हिन्दी");
    Same("@日本語チャンネル", "@日本語チャンネル");
    Same("@강", "@강");
    Same("@하늘", "@하늘");
    Same("@가a", "@가a");
    Same("@ab", null);
    Same("@a", null);
    Same("@日", "@日");
    Same("@あ", null);
    Same("@あい", "@あい");
    Same("@ア", null);
    Same("@አማ", "@አማ");
    Same("@አ", null);
    Same("@1", null);
    Same("@\uD800", null);
    Same("@\uD800x강", null);
    Same("https://www.youtube.com/@%ED%9E", null);
    Same("https://www.youtube.com/@\uD800", null);
    Same("https://www.youtube.com/@강", "@강");
    Same("@" + new string('a', 31), null);
    Same("@" + new string('a', 30), "@" + new string('a', 30));
    Same("@@abc", null);
    Same("@...", null);
    Same("@a b c", null);
    Same("@abc/live", null);
    Same("@abc?x", null);
    Same("@abc%41", null);

    Same(Id, "channel/" + Id);
    Same("UCabcdefghijklmnopqrstu", null);
    Same(Id + "x", null);
    Same("UCabcdefghijklmnopqrst!v", null);
    Same("abcDEF12345", null); // a bare video id is never a channel

    Same("https://www.youtube.com/@handle", "@handle");
    Same("youtube.com/@handle/", "@handle");
    Same("http://m.youtube.com/@handle/live", "@handle");
    Same("https://www.youtube.com/@handle/streams?si=abc&feature=share#top", "@handle");
    Same("https://music.youtube.com/@handle", "@handle");
    Same("https://www.youtube.com/%40handle/videos", "@handle");
    Same("https://www.youtube.com/@하늘빛/live", "@하늘빛");
    Same("https://www.youtube.com/@%ED%95%98%EB%8A%98%EB%B9%9B/streams", "@하늘빛");
    Same("https://www.youtube.com/channel/" + Id, "channel/" + Id);
    Same("https://www.youtube.com/channel/" + Id + "/live?x=1", "channel/" + Id);
    Same("https://www.youtube.com/c/MyName", "c/MyName");
    Same("https://www.youtube.com/c/내채널/streams", "c/내채널");
    Same("https://www.youtube.com/user/OldName/videos", "user/OldName");

    Same("https://evil.com/@handle", null);
    Same("https://youtube.com.evil.com/@handle", null);
    Same("https://evil.com/youtube.com/@handle", null);
    Same("https://youtu.be/@handle", null);
    Same("https://user@www.youtube.com/@handle", null);
    Same("https://www.youtube.com:8443/@handle", null);
    Same("ftp://www.youtube.com/@handle", null);
    Same("javascript:alert(1)", null);
    Same("https://www.youtube.com/watch?v=abcDEF12345", null);
    Same("https://www.youtube.com/live/abcDEF12345", null);
    Same("https://www.youtube.com/@handle/unknown", null);
    Same("https://www.youtube.com/@handle/live/extra", null);
    Same("https://www.youtube.com//@handle", null);
    Same("https://www.youtube.com/@handle/../@other", null);
    Same("https://www.youtube.com/@ha%2Fndle", null);
    Same("https://www.youtube.com/@ha%3Fndle", null);
    Same("https://www.youtube.com/@ha%2523ndle", null);
    Same("https://www.youtube.com/@ha%00ndle", null);
    Same("https://www.youtube.com/@ha%0Andle", null);
    Same("https://www.youtube.com/@ha%FFndle", null);
    Same("https://www.youtube.com/@ha\\ndle", null);
    Same("https://www.youtube.com/@ha\nndle", null);
    Same("https://www.youtube.com/channel/UCshort", null);
    Same("https://www.youtube.com/channel/" + Id + "/a/b", null);
    Same("https://www.youtube.com/c/", null);
    Same("https://www.youtube.com/customname", null);
    Same("https://www.youtube.com/", null);
    Same("youtube.com", null);
    Same("", null);
    Same("   ", null);
    Same(null, null);
    Same(new string('a', 3000), null);

    Check(YouTubeInput.IsChannelId(Id), "Channel id accepted");
    Check(
      !YouTubeInput.IsChannelId(null)
        && !YouTubeInput.IsChannelId("UC")
        && !YouTubeInput.IsChannelId("XC" + Id.Substring(2)),
      "Bad channel ids refused"
    );
    Check(YouTubeInput.VideoId("https://www.youtube.com/watch?v=abcDEF12345") == "abcDEF12345", "VideoId unchanged");
    Check(YouTubeInput.VideoId("@handle") == null, "A bare handle is not a video");
    Console.WriteLine("PASS  channel input");
  }

  // Each kind of input has its own reader.
  private static void Parts()
  {
    Check(YouTubeUrl.TryParse("youtube.com/@a", out var uri) && uri.Scheme == "https", "The scheme may be left out");
    Check(
      !YouTubeUrl.TryParse("ftp://youtube.com", out _)
        && !YouTubeUrl.TryParse("https://u@youtube.com", out _)
        && !YouTubeUrl.TryParse("https://youtube.com:81", out _),
      "Only plain web addresses"
    );
    Check(YouTubeUrl.IsSite("m.youtube.com") && !YouTubeUrl.IsSite("youtu.be"), "Channel pages are on the site");
    Check(VideoLink.Id("youtu.be/abcDEF12345") == "abcDEF12345", "Short link");
    Check(VideoLink.Id("youtube.com/watch?v=short&v=abcDEF12345") == null, "Only the first v counts");
    Check(ChannelLink.Reference("c/MyName/live") == "c/MyName", "Saved form with a tab");
    Check(ChannelLink.Reference("youtube.com/watch") == null, "Not a channel page");
    Check(ChannelName.Handle("@강") == "@강" && ChannelName.Handle("@ab") == null, "Handle lengths");
    Check(ChannelName.IsLegacy("a") && !ChannelName.IsLegacy("a.b"), "Legacy names have no dots");
  }

  private static void VideoLinks()
  {
    const string id = "a_b-Cd12x3Z";
    foreach (
      string link in new[]
      {
        "  " + id,
        "https://youtu.be/" + id + "?si=z",
        "youtube.com/live/" + id,
        "www.youtube.com/watch?t=1&v=" + id,
        "https://m.youtube.com/shorts/" + id,
        "https://www.youtube.com/live_chat?v=" + id,
        "youtube.com/embed/" + id,
      }
    )
      Check(YouTubeInput.VideoId(link) == id, "valid video: " + link);
    foreach (
      string link in new[]
      {
        null,
        "",
        "hello",
        "https://youtube.com.invalid/watch?v=" + id,
        "file://" + id,
        "https://www.youtube.com@invalid.example/watch?v=" + id,
        "https://invalid@youtube.com/watch?v=" + id,
        "https://youtube.com/@example/live",
        "https://youtu.be/" + id + "/foo",
        "https://youtu.be/aaaaaaaaaa%",
      }
    )
      Check(YouTubeInput.VideoId(link) == null, "invalid video: " + link);
  }
}
