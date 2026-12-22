using ElementChat.Chat;
using ElementChat.Overlay.Body;
using ElementChat.Session;
using ElementChat.YouTube.Channels;
using ElementKit;
using ElementUI;
using static ElementUI.UI;
using Color = UnityEngine.Color;
using GUIUtility = UnityEngine.GUIUtility;

namespace ElementChat.Editing;

/// <summary>
/// Where the chat comes from, as the top bar of the editing screen's chat
/// window: a lamp, then a field for a channel or a stream link while nothing
/// is connected, or the connected source with what it is doing; and, only
/// when something needs the player, one line under it that says what happened
/// and what to do. <see cref="Recording"/> is the replay switch on the window's
/// bottom bar.
/// </summary>
/// <remarks>
/// <para>
/// A channel is remembered: its chat connects whenever it goes live, in this
/// game session and the next, until the player disconnects it. A stream link
/// connects that one stream. The field says which of the two it holds before
/// the player connects, and Connect stays off until it holds one.
/// </para>
/// <para>
/// Session controls are deliberately outside <see cref="ChatSettings"/>:
/// neither the clipboard nor the field is part of Element's undo history, its
/// looks or its profile exports, and connecting or recording applies to every
/// chat element at once.
/// </para>
/// </remarks>
internal static class ConnectionPanel
{
  // What the field holds.
  private const int LinkHelp = -2,
    NameHelp = -1,
    Nothing = 0,
    Video = 1,
    Channel = 2;

  // What the bar shows: the field, the connected source, or that a replay's chat is playing.
  private const int Field = 0,
    Connected = 1,
    Replaying = 2;

  private static readonly UiColor LampOff = new Color(.36f, .36f, .36f, 1f);
  private static readonly UiColor LampBusy = new Color(.878f, .643f, .345f, 1f);
  private static readonly UiColor LampLive = new Color(1f, .306f, .271f, 1f);
  private static readonly UiColor LampBad = new Color(1f, .659f, .529f, 1f);
  private static readonly UiColor LampReplay = new Color(.42f, .66f, 1f, 1f);
  private static readonly UiColor HaloBusy = new Color(.878f, .643f, .345f, .16f);
  private static readonly UiColor HaloLive = new Color(1f, .306f, .271f, .18f);
  private static readonly UiColor LiveTag = new Color(.898f, .204f, .169f, 1f);
  private static readonly UiColor OnLiveTag = new Color(1f, 1f, 1f, 1f);
  private static readonly UiColor Refused = new Color(1f, .659f, .529f, 1f);
  private static readonly UiColor WarmFill = new Color(.165f, .11f, .082f, 1f);
  private static readonly UiColor WarmInk = new Color(1f, .722f, .612f, 1f);
  private static readonly UiColor CalmFill = new Color(.098f, .106f, .125f, 1f);
  private static readonly UiColor CalmInk = new Color(.788f, .808f, .839f, 1f);
  private static readonly UiColor EdgeAtRest = ChatChrome.Hair;

  public static View Body<T>(EditorViewModel<T> vm)
    where T : class, new()
  {
    string L(string ko, string en) => vm.L(ko, en);
    // After a stream that could not be joined, its link is back in the field to mend or try again.
    State<string> input = new(CurrentChat.Session.Source);
    State<int> holds = new(Kind(input.Value));
    State<float> nudge = new(0);
    Timeline blink = Timeline.Periodic(.6f);
    Polled<bool> active = vm.Poll(() => CurrentChat.Session.Active);
    Polled<bool> channel = vm.Poll(() => CurrentChat.Session.IsChannel);
    Polled<string> video = vm.Poll(() => CurrentChat.Session.Video);
    Polled<int> retrySeconds = vm.Poll(() => CurrentChat.Session.RetrySeconds);
    Polled<bool> canRetry = vm.Poll(() => CurrentChat.Session.CanRetry);
    Polled<string> source = vm.Poll(() => CurrentChat.Session.Source);
    Polled<ConnectionState> status = vm.Poll(() => CurrentChat.Session.Status);
    Polled<bool> playing = vm.Poll(() => CurrentChat.Session.Playing);
    Polled<bool> chat = vm.Poll(() => CurrentChat.Session.Display.Length != 0);

    // Says no the way a person does: the field shakes its head, and the notice says what would work.
    void Refuse(string notice)
    {
      vm.Notice(notice, true);
      nudge.Value = 6;
      Runtime.Delay(.07f, () => nudge.Value = -4);
      Runtime.Delay(.14f, () => nudge.Value = 0);
    }

    void Typed(string text) => holds.Value = Kind(text);

    void Paste()
    {
      string copied = GUIUtility.systemCopyBuffer;
      string video = YouTubeInput.VideoId(copied);
      string found = video ?? YouTubeInput.Channel(copied);
      if (found == null)
      {
        Refuse(
          L(
            "YouTube 채널 주소나 방송 링크를 복사한 뒤 다시 눌러 주세요.",
            "Copy a YouTube channel or stream link, then press Paste again."
          )
        );
        return;
      }
      input.Value = found;
      holds.Value = video != null ? Video : Channel;
    }

    void Connect()
    {
      bool remembers = Kind(input.Value) == Channel;
      if (!CurrentChat.Session.Connect(input.Value))
      {
        Refuse(
          L(
            "YouTube 채널 주소(@이름)나 방송 링크를 넣으면 연결할 수 있어요.",
            "Enter a YouTube channel (@name) or a stream link to connect."
          )
        );
        return;
      }
      // What it was understood as, for the day it is back in the field.
      input.Value = CurrentChat.Session.Source;
      holds.Value = remembers ? Channel : Video;
      if (remembers)
        vm.Notice(
          L("채널을 저장했어요. 방송을 시작하면 자동으로 연결돼요.", "Channel saved. Chat connects when it goes live.")
        );
    }

    void CheckNow()
    {
      if (!CurrentChat.Session.CanRetry)
        return;
      CurrentChat.Session.Retry();
      if (CurrentChat.Session.Video.Length != 0)
        vm.Notice(L("새 방송이 있는지 확인하고 있어요.", "Checking for a new stream."));
    }

    void Disconnect()
    {
      bool remembered = CurrentChat.Session.IsChannel;
      CurrentChat.Session.Disconnect();
      if (remembered)
        vm.Notice(L("자동 연결을 껐어요.", "Auto-connect is off."));
    }

    View Lamp() =>
      ZStack(
          Circle().Fill(() => Halo(status.Value, active.Value, playing.Value)).Frame(width: 18, height: 18),
          If(
            () => Lit(status.Value, active.Value, playing.Value),
            () => Circle().Fill(() => Ink(status.Value, playing.Value)).Frame(width: 10, height: 10),
            () => Circle().Stroke(LampOff, 1.5f).Frame(width: 10, height: 10)
          )
        )
        .Frame(width: 22, height: 22)
        // The timeline only runs while something reads it, so a steady lamp costs nothing.
        .Opacity(() => Busy(status.Value, active.Value, playing.Value) && !blink.Even ? .35f : 1f)
        .Animation(Motion.EaseInOut(.45f), value: () => Busy(status.Value, active.Value, playing.Value) && blink.Even);

    // Says what the field holds, so the player knows what Connect will do before pressing it.
    View Chip() =>
      Text(() =>
          holds.Value == NameHelp ? vm.L("이름 앞에 @ 입력", "Start with @")
          : holds.Value == LinkHelp ? vm.L("YouTube 주소 확인", "Check YouTube link")
          : holds.Value == Channel ? vm.L("채널 · 자동 연결", "Channel · auto-connects")
          : vm.L("방송 · 이번 한 번", "Stream · this once")
        )
        .Font(Font.Caption.Sized(11.5f))
        .LineLimit(1)
        .Foreground(() => holds.Value < Nothing ? Colors.Muted : Colors.Accent)
        .LayoutPriority(1)
        .Padding(new Insets(0, 9))
        .Frame(height: 22)
        .Background(Capsule().Fill(() => holds.Value < Nothing ? Colors.Muted : Colors.Accent).Opacity(.18f));

    View Idle() =>
      HStack(
        8,
        HStack(
            8,
            TextField(input.ToBinding(), L("채널 주소나 방송 링크", "Channel or stream link"))
              .TextFieldStyle(TextFieldStyle.Plain)
              .CharacterLimit(2048)
              .OnTextChanged(Typed)
              .OnSubmit(_ => Connect())
              .Font(Font.Caption.Sized(13))
              .Frame(maxWidth: float.PositiveInfinity),
            If(() => holds.Value != Nothing, Chip)
          )
          .Padding(new Insets(0, 12, 0, 6))
          .Frame(maxWidth: float.PositiveInfinity, height: 34)
          .Background(RoundedRectangle(8).Fill(ChatChrome.Well))
          .Overlay(RoundedRectangle(8).Stroke(() => nudge.Value != 0 ? Refused : EdgeAtRest, 1).AllowsHitTesting(false))
          .Offset(x: () => nudge.Value)
          .Animation(Motion.EaseOut(.06f), value: () => nudge.Value),
        ChatChrome.BarButton(L("붙여넣기", "Paste"), Paste),
        ChatChrome
          .BarButton(L("연결", "Connect"), Connect, ButtonStyle.Prominent)
          .Disabled(() => holds.Value <= Nothing)
      );

    View Source() =>
      HStack(
        8,
        HStack(
            9,
            Text(() => source.Value).Font(Font.Caption.Sized(14)).LineLimit(1).Hint(() => source.Value),
            If(
              () => status.Value == ConnectionState.Live,
              () =>
                Text("LIVE")
                  .Font(Font.Caption.Sized(10.5f))
                  .Foreground(OnLiveTag)
                  .LineLimit(1)
                  .Padding(new Insets(2, 6))
                  .Background(RoundedRectangle(4).Fill(LiveTag))
                  .Hint(() => video.Value)
                  .LayoutPriority(1)
            ),
            Text(() => Doing(status.Value, video.Value.Length != 0, chat.Value, vm.Korean))
              .Font(Font.Caption.Sized(13))
              .Foreground(Colors.Muted)
              .LineLimit(1)
              .LayoutPriority(1)
          )
          .Frame(maxWidth: float.PositiveInfinity, alignment: Alignment.Leading),
        // The previous room can stay open after a restart.
        If(
          () => canRetry.Value && CanCheck(status.Value),
          () =>
            ChatChrome
              .BarButton(L("지금 확인", "Check now"), CheckNow)
              .Hint(() => vm.L("현재 채팅을 유지하며 새 방송을 찾아요", "Check for a new stream without disconnecting"))
        ),
        ChatChrome
          .BarButton(L("연결 해제", "Disconnect"), Disconnect)
          .Hint(() =>
            channel.Value
              ? vm.L("이 채널의 자동 연결도 함께 꺼져요", "This also stops the channel connecting by itself")
              : ""
          )
      );

    View Replay() =>
      Text(L("리플레이에 저장된 채팅", "Chat saved in this replay"))
        .Font(Font.Caption.Sized(13))
        .Foreground(Colors.Muted)
        .LineLimit(1)
        .Frame(maxWidth: float.PositiveInfinity, alignment: Alignment.Leading);

    View bar = HStack(
        8,
        Lamp(),
        Switch(
            () => Shows(active.Value, playing.Value),
            shows =>
              shows == Field ? Idle()
              : shows == Connected ? Source()
              : Replay()
          )
          .Frame(maxWidth: float.PositiveInfinity)
      )
      .Padding(new Insets(0, 14, 0, 9))
      .Frame(maxWidth: float.PositiveInfinity, height: ChatChrome.BarHeight);

    // One line, only while something needs the player: what happened and what to do, with the one action that helps.
    View line = If(
      () => !playing.Value && Problem(status.Value, channel.Value, vm.Korean, retrySeconds.Value).Length != 0,
      () =>
        HStack(
            10,
            Text(() => Problem(status.Value, channel.Value, vm.Korean, retrySeconds.Value))
              .Font(Font.Caption.Sized(12.5f))
              .Foreground(() => status.Value == ConnectionState.Ended ? CalmInk : WarmInk)
              .LineLimit(1)
              .Frame(maxWidth: float.PositiveInfinity, alignment: Alignment.Leading),
            If(() => !active.Value, () => ChatChrome.MiniClose(CurrentChat.Session.Disconnect))
          )
          .Padding(new Insets(0, 38, 0, 9))
          .Frame(maxWidth: float.PositiveInfinity, height: 34)
          .Background(Rectangle().Fill(() => status.Value == ConnectionState.Ended ? CalmFill : WarmFill))
    );

    // Drawn the same wherever it stands, a property column included.
    return VStack(0, bar, line).ControlStyle(null).OnDispose(blink.Dispose);
  }

  /// <summary>
  /// The replay switch: whether new messages are saved in TUFReplay's replays,
  /// with the viewers' names. It says so itself, since a shared replay shows them.
  /// </summary>
  public static View Recording<T>(EditorViewModel<T> vm)
    where T : class, new()
  {
    Polled<bool> ready = vm.Poll(() => CurrentChat.Session.ReplayAvailable);
    Polled<bool> saves = vm.Poll(() => CurrentChat.Session.ReplayAvailable && CurrentChat.Session.Record);
    Polled<bool> full = vm.Poll(() => CurrentChat.Session.LimitReached);
    Polled<bool> playing = vm.Poll(() => CurrentChat.Session.Playing);
    return Button(
        HStack(
          10,
          Text(() => Saving(ready.Value, full.Value, vm.Korean))
            .Font(Font.Caption.Sized(12.5f))
            .Foreground(() => ready.Value && !playing.Value ? Colors.Foreground : Colors.Muted)
            .LineLimit(1),
          ChatChrome.Knob(saves).Opacity(() => ready.Value && !playing.Value ? 1f : .4f)
        ),
        () => CurrentChat.Session.Record = !CurrentChat.Session.Record,
        ButtonStyle.Plain
      )
      .Disabled(() => !ready.Value || playing.Value)
      .Hint(() => SavingHint(ready.Value, saves.Value, full.Value, vm.Korean));
  }

  private static int Kind(string text)
  {
    if (string.IsNullOrWhiteSpace(text))
      return Nothing;
    if (YouTubeInput.VideoId(text) != null)
      return Video;
    if (YouTubeInput.Channel(text) != null)
      return Channel;
    // Keep partial handles quiet while typing. A pasted URL or bare channel
    // name should explain why the connect button is disabled.
    if (text.Contains("/") || text.Contains(":") || text.Contains("youtube."))
      return LinkHelp;
    if (text.TrimStart().StartsWith("@", System.StringComparison.Ordinal) || text.Length < 3)
      return Nothing;
    return NameHelp;
  }

  [Pure]
  private static int Shows(bool active, bool playing) =>
    playing ? Replaying
    : active ? Connected
    : Field;

  // Whether the lamp is on at all: hollow while nothing is connected and nothing went wrong.
  [Pure]
  private static bool Lit(ConnectionState status, bool active, bool playing) =>
    playing || active || status != ConnectionState.Idle;

  // Whether the lamp breathes: something is on its way.
  [Pure]
  private static bool Busy(ConnectionState status, bool active, bool playing) =>
    !playing && active && status is ConnectionState.Connecting or ConnectionState.Switching or ConnectionState.Retrying;

  // Whether asking the channel again now could change anything.
  [Pure]
  private static bool CanCheck(ConnectionState status) =>
    status
      is ConnectionState.Waiting
        or ConnectionState.Live
        or ConnectionState.Switching
        or ConnectionState.Retrying
        or ConnectionState.NotFound
        or ConnectionState.NetworkError
        or ConnectionState.WebChanged
        or ConnectionState.Disabled;

  [Pure]
  private static UiColor Ink(ConnectionState status, bool playing) =>
    playing ? LampReplay
    : status == ConnectionState.Live ? LampLive
    : status
      is ConnectionState.Connecting
        or ConnectionState.Waiting
        or ConnectionState.Switching
        or ConnectionState.Retrying
      ? LampBusy
    : status == ConnectionState.Ended ? LampOff
    : LampBad;

  [Pure]
  private static UiColor Halo(ConnectionState status, bool active, bool playing) =>
    playing || !active ? ChatChrome.None
    : status == ConnectionState.Live ? HaloLive
    : status is ConnectionState.Connecting or ConnectionState.Switching or ConnectionState.Retrying ? HaloBusy
    : ChatChrome.None;

  // Beside the connected source: what it is doing, in a few words. Live says so with its tag.
  [Pure]
  private static string Doing(ConnectionState status, bool joined, bool chat, bool ko) =>
    status switch
    {
      ConnectionState.Connecting when joined => ko ? "채팅 연결 중…" : "Joining the chat…",
      ConnectionState.Connecting => ko ? "채널 찾는 중…" : "Finding the channel…",
      ConnectionState.Waiting => ko ? "방송 대기 중" : "Waiting for a stream",
      ConnectionState.Switching => ko ? "새 방송으로 옮기는 중…" : "Moving to the new stream…",
      ConnectionState.Retrying => ko ? "다시 연결하는 중…" : "Reconnecting…",
      ConnectionState.Live when !chat => ko ? "첫 채팅 대기 중" : "Waiting for the first message",
      _ => "",
    };

  // What went wrong and what to do about it; empty while nothing needs the player. A channel keeps being
  // followed through all of these, so its lines say what happens by itself.
  [Pure]
  private static string Problem(ConnectionState status, bool channel, bool ko, int retrySeconds) =>
    status switch
    {
      ConnectionState.NotFound when channel => ko
        ? "채널을 찾지 못했어요. 주소를 다시 확인해 주세요."
        : "This channel wasn't found. Check the address.",
      ConnectionState.NotFound => ko
        ? "방송을 찾지 못했어요. 공개 방송 링크인지 확인해 주세요."
        : "This stream wasn't found. Check that the link is a public stream.",
      ConnectionState.Ended => ko ? "방송이 끝났어요." : "This stream has ended.",
      ConnectionState.Disabled when channel => ko
        ? "아직 채팅을 열 수 없어요. 새 방송과 채팅을 자동으로 확인할게요."
        : "Chat isn't available yet. We'll keep checking for a live chat.",
      ConnectionState.Disabled => ko ? "방송이 끝났거나 채팅이 꺼져 있어요." : "The stream ended or its chat is off.",
      ConnectionState.WebChanged when channel => ko
        ? "채팅을 읽지 못했어요. 자동으로 다시 시도할게요. 계속되면 업데이트를 확인해 주세요."
        : "We couldn't read chat. We'll retry. If this continues, check for updates.",
      ConnectionState.WebChanged => ko
        ? "채팅을 읽지 못했어요. 다시 연결해도 계속되면 업데이트를 확인해 주세요."
        : "We couldn't read chat. Reconnect and check for updates if this continues.",
      ConnectionState.RateLimited when channel && retrySeconds > 0 => ko
        ? $"YouTube 요청 제한으로 {retrySeconds / 60}:{retrySeconds % 60:00} 뒤에 자동으로 다시 확인해요."
        : $"YouTube is limiting requests. Retrying in {retrySeconds / 60}:{retrySeconds % 60:00}.",
      ConnectionState.RateLimited when channel => ko ? "다시 확인하는 중…" : "Checking again…",
      ConnectionState.RateLimited => ko
        ? "YouTube가 요청을 잠시 막았어요. 잠시 뒤 다시 연결해 주세요."
        : "YouTube is limiting requests. Connect again in a moment.",
      ConnectionState.Forbidden => ko
        ? "로그인 없이 볼 수 있는 공개 채팅인지 확인해 주세요."
        : "Check that the chat is public and needs no sign-in.",
      ConnectionState.NetworkError when channel => ko
        ? "인터넷 연결을 확인해 주세요. 연결되면 자동으로 이어져요."
        : "Check your internet connection. The chat resumes by itself.",
      ConnectionState.NetworkError => ko
        ? "인터넷 연결을 확인하고 다시 연결해 주세요."
        : "Check your internet connection, then connect again.",
      _ => "",
    };

  // The replay switch's own words: they name what is saved, since a shared replay shows it.
  [Pure]
  private static string Saving(bool ready, bool full, bool ko) =>
    !ready ? (ko ? "TUFReplay가 있으면 리플레이에 저장" : "Replays save chat with TUFReplay")
    : full ? (ko ? "이번 시도의 저장 한도에 도달" : "This run's recording is full")
    : ko ? "이름·채팅을 리플레이에 저장"
    : "Save names and chat in replays";

  [Pure]
  private static string SavingHint(bool ready, bool saves, bool full, bool ko)
  {
    if (!ready)
      return ko
        ? "TUFReplay 1.4.1 이상을 켜면 채팅도 리플레이에 저장할 수 있어요"
        : "Turn on TUFReplay 1.4.1 or later to save chat in replays";
    if (full)
      return ko
        ? "이번 시도는 더 저장하지 않아요. 다음 시도부터 다시 저장해요"
        : "Nothing more is saved this run. The next run records again";
    if (saves)
      return ko
        ? "공유한 리플레이에는 시청자 이름과 채팅도 보여요. 모든 채팅 요소에 바로 적용돼요"
        : "A shared replay shows viewers' names and messages. Applies to every chat element at once";
    return ko ? "새 채팅은 리플레이에 저장하지 않아요" : "New messages stay out of replays";
  }
}
