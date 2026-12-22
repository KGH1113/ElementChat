using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using ElementChat.Tests.Support;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.LiveChat;
using ElementChat.YouTube.Web;
using TMPro;
using UnityEngine;

namespace Element.Editor
{
  public static partial class SettingsPreview
  {
    // Exercise the same controls a player uses. Neither the OS clipboard nor a
    // player preference is read, and no request is made by this fixture.
    private sealed class ChannelFixture : IChannelDirectory, IYouTubeApi
    {
      public string ChannelId => "UC0123456789012345678901";
      public volatile string[] Videos = Array.Empty<string>();
      public bool Korean;
      public volatile bool Ended;
      public volatile ConnectionState Failure;
      public volatile bool Opening;
      public readonly TaskCompletionSource<string> OpenReplacement = new(
        TaskCreationOptions.RunContinuationsAsynchronously
      );

      public Task<string[]> LiveAsync(CancellationToken cancel)
      {
        if (Failure != ConnectionState.Idle)
          throw new YouTubeFailure(Failure);
        return Task.FromResult(Videos);
      }

      public Task<string> ResolveAsync(string videoId, CancellationToken cancel)
      {
        if (videoId != "stream-bbbb")
          return Task.FromResult(videoId);
        Opening = true;
        return OpenReplacement.Task;
      }

      public void Dispose() { }

      public Task<YouTubePage> ReadAsync(string chatId, string pageToken, CancellationToken cancel)
      {
        if (Ended)
          throw new YouTubeFailure(ConnectionState.Ended);
        bool first = chatId == "stream-aaaa";
        string word = first ? (Korean ? "첫 방송" : "First stream") : (Korean ? "다시 왔어요" : "We're back");
        var item = new YouTubeItem
        {
          Id = chatId,
          AuthorId = "host",
          Line = new ChatLine
          {
            Name = Korean ? "한별" : "Sky",
            Text = word,
            Role = ChatLine.Owner,
          },
        };
        return Task.FromResult(
          new YouTubePage
          {
            NextToken = chatId,
            IntervalMs = 60000,
            Items = new[] { item },
          }
        );
      }
    }

    private static void CheckChannelEditor(
      GameObject workspace,
      Action apply,
      Action<string> press,
      Action<string> save,
      bool korean
    )
    {
      var fixture = new ChannelFixture { Korean = korean };
      string handle = korean ? "@한별" : "@Daybreak";
      int Copies(string word) =>
        workspace.GetComponentsInChildren<TextMeshProUGUI>(false).Count(t => t.text.Contains(word));
      void Enter(string text)
      {
        var field = workspace
          .GetComponentsInChildren<TMP_InputField>(false)
          .Single(f =>
            f.placeholder is TMP_Text label && label.text == L("채널 주소나 방송 링크", "Channel or stream link")
          );
        field.text = text;
        field.onEndEdit.Invoke(text);
        apply();
      }

      StopChat();
      var preferences = new MemoryPreferences();
      StartChat(preferences, _ => fixture, () => fixture);
      long now = _session.NowMs;
      void Wait(Func<bool> ready)
      {
        bool ok = SpinWait.SpinUntil(
          () =>
          {
            _session.Tick(now);
            return ready();
          },
          3000
        );
        Assert(ok, "Editor channel state: " + _session.Status + " " + _session.Video);
        apply();
      }
      try
      {
        Enter("https://youtu.be/stream-aaaa");
        Assert(Copies(L("방송 · 이번 한 번", "Stream · this once")) == 1, "Direct link only lasts one session");
        Enter("https://youtube.com.evil.invalid/@example");
        Assert(
          Copies(L("방송 · 이번 한 번", "Stream · this once")) == 0
            && Copies(L("채널 · 자동 연결", "Channel · auto-connects")) == 0
            && !_session.Active,
          "Invalid source cleared"
        );
        Readable(L("YouTube 주소 확인", "Check YouTube link"));
        Enter("Daybreak");
        Readable(L("이름 앞에 @ 입력", "Start with @"));
        Enter("@");
        Assert(Copies(L("이름 앞에 @ 입력", "Start with @")) == 0, "No premature error while typing a handle");
        Enter("https://www.youtube.com/" + handle + "/streams?source=example");
        Assert(Copies(L("채널 · 자동 연결", "Channel · auto-connects")) == 1, "Channel auto-connect notice");
        press(L("연결", "Connect"));
        Wait(() => _session.Status == ConnectionState.Waiting);
        Assert(
          preferences.Channel == handle + "|" + fixture.ChannelId
            && Copies(L("방송 대기 중", "Waiting for a stream")) == 1,
          "Remembered channel without the share parameters, visible waiting state"
        );
        save("waiting");
        fixture.Videos = new[] { "stream-aaaa" };
        now += 1200;
        _session.Tick(now);
        press(L("지금 확인", "Check now"));
        Wait(() => _session.Status == ConnectionState.Live && _session.Display.Length == 1);
        string first = L("첫 방송", "First stream");
        string second = L("다시 왔어요", "We're back");
        Assert(Copies(first) == 2 && Copies("LIVE") == 1, "Only the two scenes mirror live text");
        save("live");
        press(L("예시", "Sample"));
        apply();
        Assert(Copies(first) == 0 && _session.Display.Length == 1, "Sample mode never replaces live input");
        fixture.Videos = new[] { "stream-bbbb", "stream-aaaa" };
        // The previous chat still works and the next scheduled check is
        // several seconds away. A manual check should find the restart now.
        now += 1100;
        _session.Tick(now);
        Readable(L("지금 확인", "Check now"));
        press(L("지금 확인", "Check now"));
        Wait(() => fixture.Opening);
        press(L("실시간", "Live"));
        apply();
        Assert(
          _session.Video == "stream-aaaa" && Copies(first) == 2 && Copies(second) == 0 && Copies("LIVE") == 1,
          "Both scenes keep showing the still-live room while the next one opens"
        );
        press(L("예시", "Sample"));
        fixture.OpenReplacement.SetResult("stream-bbbb");
        Wait(() => _session.Video == "stream-bbbb" && _session.Display.Length == 1);
        Assert(Copies(second) == 0, "The sample stays selected when a new stream starts");
        press(L("실시간", "Live"));
        apply();
        Assert(Copies(second) == 2 && Copies(first) == 0, "Both scenes show the replacement, never the retired chat");
        press(L("연결 해제", "Disconnect"));
        apply();
        Assert(
          !_session.Active && preferences.Channel == "" && _session.Display.Length == 0 && Copies(second) == 0,
          "Disconnect clears chat and disables auto-connect"
        );
        void Readable(string words)
        {
          var item = workspace
            .GetComponentsInChildren<TextMeshProUGUI>(false)
            .FirstOrDefault(t => t.text.Contains(words));
          Assert(
            item != null && !item.isTextTruncated && item.rectTransform.rect.width > 1,
            "Readable source bar at " + ChatViewport.Size + " for " + words
          );
        }
        fixture.Videos = Array.Empty<string>();
        fixture.Failure = ConnectionState.WebChanged;
        string longest = "@" + new string(korean ? '봄' : 'W', 30);
        Enter(longest);
        press(L("연결", "Connect"));
        Wait(() => _session.Status == ConnectionState.WebChanged);
        save("unavailable");
        Readable(L("채팅을 읽지 못했어요", "We couldn't read chat"));
        Readable(L("채널을 저장했어요", "Channel saved."));
        Readable(L("연결 해제", "Disconnect"));
        Readable(L("지금 확인", "Check now"));
        fixture.Failure = ConnectionState.RateLimited;
        now += 1100;
        _session.Tick(now);
        press(L("지금 확인", "Check now"));
        Wait(() => _session.Status == ConnectionState.RateLimited);
        Readable("1:00");
        now += 10000;
        _session.Tick(now);
        apply();
        Readable("0:50");
        Assert(Copies(L("지금 확인", "Check now")) == 0, "No retries during the server cooldown");
        fixture.Failure = ConnectionState.Idle;
        now += 50001;
        Wait(() => _session.Status == ConnectionState.Waiting);
        save("long");
        Readable(L("방송 대기 중", "Waiting for a stream"));
        Readable(L("연결 해제", "Disconnect"));
        Readable(L("지금 확인", "Check now"));
        Assert(preferences.Channel == longest + "|" + fixture.ChannelId, "The actual channel remains intact");
        press(L("연결 해제", "Disconnect"));
        apply();
        string legacy = "user/" + new string(korean ? '라' : 'W', 100);
        Enter("https://youtube.com/" + legacy);
        press(L("연결", "Connect"));
        Wait(() => _session.Status == ConnectionState.Waiting);
        save("legacy");
        Readable(L("방송 대기 중", "Waiting for a stream"));
        Readable(L("연결 해제", "Disconnect"));
        Readable(L("지금 확인", "Check now"));
        Assert(
          preferences.Channel == legacy + "|" + fixture.ChannelId,
          "Display clipping keeps the stored channel intact"
        );
        press(L("연결 해제", "Disconnect"));
        apply();
        fixture.Ended = true;
        Enter("https://youtu.be/stream-aaaa");
        press(L("연결", "Connect"));
        Wait(() => _session.Status == ConnectionState.Ended);
        Readable(L("방송이 끝났어요.", "This stream has ended."));
        Assert(
          !_session.Active
            && _session.Display.Length == 0
            && preferences.Channel == ""
            && Copies(L("지금 확인", "Check now")) == 0
            && Copies("LIVE") == 0,
          "No live actions after direct broadcast ends"
        );
        Debug.Log(
          "ELEMENT_CHAT_CHANNEL_OK "
            + (korean ? "ko" : "en")
            + " waiting, check now, live, sample, restart, opt-out, errors and long channels"
        );
      }
      finally
      {
        StopChat();
        StartChat();
      }
    }
  }
}
