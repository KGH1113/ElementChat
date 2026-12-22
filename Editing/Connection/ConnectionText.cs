using System;
using ElementChat.Chat;
using ElementUI;

namespace ElementChat.Editing.Connection;

// Every word of the connection bar, its line and the replay switch, in the player's language.
internal sealed class ConnectionText
{
  private readonly Func<string, string, string> _l;

  // say: the editor's vm.L(korean, english).
  public ConnectionText(Func<string, string, string> say) => _l = say;

  public string FieldPlaceholder => _l("채널 주소나 방송 링크", "Channel or stream link");
  public string Paste => _l("붙여넣기", "Paste");
  public string Connect => _l("연결", "Connect");
  public string CheckNow => _l("지금 확인", "Check now");
  public string Disconnect => _l("연결 해제", "Disconnect");
  public string ReplayChat => _l("리플레이에 저장된 채팅", "Chat saved in this replay");

  public string NothingToPaste =>
    _l(
      "YouTube 채널 주소나 방송 링크를 복사한 뒤 다시 눌러 주세요.",
      "Copy a YouTube channel or stream link, then press Paste again."
    );

  public string NothingToConnect =>
    _l(
      "YouTube 채널 주소(@이름)나 방송 링크를 넣으면 연결할 수 있어요.",
      "Enter a YouTube channel (@name) or a stream link to connect."
    );

  public string ChannelSaved =>
    _l("채널을 저장했어요. 방송을 시작하면 자동으로 연결돼요.", "Channel saved. Chat connects when it goes live.");

  public string Checking => _l("새 방송이 있는지 확인하고 있어요.", "Checking for a new stream.");
  public string AutoConnectOff => _l("자동 연결을 껐어요.", "Auto-connect is off.");

  // The field's chip.
  [Pure]
  public string Holds(InputKind kind) =>
    kind == InputKind.NameHelp ? _l("이름 앞에 @ 입력", "Start with @")
    : kind == InputKind.LinkHelp ? _l("YouTube 주소 확인", "Check YouTube link")
    : kind == InputKind.Channel ? _l("채널 · 자동 연결", "Channel · auto-connects")
    : _l("방송 · 이번 한 번", "Stream · this once");

  [Pure]
  public string CheckNowHint() =>
    _l("현재 채팅을 유지하며 새 방송을 찾아요", "Check for a new stream without disconnecting");

  [Pure]
  public string DisconnectHint(bool channel) =>
    channel ? _l("이 채널의 자동 연결도 함께 꺼져요", "This also stops the channel connecting by itself") : "";

  // Beside the connected source: what it is doing, in a few words. Live says so with its tag.
  [Pure]
  public string Doing(ConnectionState status, bool joined, bool chat) =>
    status switch
    {
      ConnectionState.Connecting when joined => _l("채팅 연결 중…", "Joining the chat…"),
      ConnectionState.Connecting => _l("채널 찾는 중…", "Finding the channel…"),
      ConnectionState.Waiting => _l("방송 대기 중", "Waiting for a stream"),
      ConnectionState.Switching => _l("새 방송으로 옮기는 중…", "Moving to the new stream…"),
      ConnectionState.Retrying => _l("다시 연결하는 중…", "Reconnecting…"),
      ConnectionState.Live when !chat => _l("첫 채팅 대기 중", "Waiting for the first message"),
      _ => "",
    };

  // What went wrong and what to do about it; empty while nothing needs the player. A channel keeps being
  // followed through all of these, so its lines say what happens by itself.
  [Pure]
  public string Problem(ConnectionState status, bool channel, int retrySeconds) =>
    status switch
    {
      ConnectionState.NotFound when channel => _l(
        "채널을 찾지 못했어요. 주소를 다시 확인해 주세요.",
        "This channel wasn't found. Check the address."
      ),
      ConnectionState.NotFound => _l(
        "방송을 찾지 못했어요. 공개 방송 링크인지 확인해 주세요.",
        "This stream wasn't found. Check that the link is a public stream."
      ),
      ConnectionState.Ended => _l("방송이 끝났어요.", "This stream has ended."),
      ConnectionState.Disabled when channel => _l(
        "아직 채팅을 열 수 없어요. 새 방송과 채팅을 자동으로 확인할게요.",
        "Chat isn't available yet. We'll keep checking for a live chat."
      ),
      ConnectionState.Disabled => _l("방송이 끝났거나 채팅이 꺼져 있어요.", "The stream ended or its chat is off."),
      ConnectionState.WebChanged when channel => _l(
        "채팅을 읽지 못했어요. 자동으로 다시 시도할게요. 계속되면 업데이트를 확인해 주세요.",
        "We couldn't read chat. We'll retry. If this continues, check for updates."
      ),
      ConnectionState.WebChanged => _l(
        "채팅을 읽지 못했어요. 다시 연결해도 계속되면 업데이트를 확인해 주세요.",
        "We couldn't read chat. Reconnect and check for updates if this continues."
      ),
      ConnectionState.RateLimited when channel && retrySeconds > 0 => RetryingIn(retrySeconds),
      ConnectionState.RateLimited when channel => _l("다시 확인하는 중…", "Checking again…"),
      ConnectionState.RateLimited => _l(
        "YouTube가 요청을 잠시 막았어요. 잠시 뒤 다시 연결해 주세요.",
        "YouTube is limiting requests. Connect again in a moment."
      ),
      ConnectionState.Forbidden => _l(
        "로그인 없이 볼 수 있는 공개 채팅인지 확인해 주세요.",
        "Check that the chat is public and needs no sign-in."
      ),
      ConnectionState.NetworkError when channel => _l(
        "인터넷 연결을 확인해 주세요. 연결되면 자동으로 이어져요.",
        "Check your internet connection. The chat resumes by itself."
      ),
      ConnectionState.NetworkError => _l(
        "인터넷 연결을 확인하고 다시 연결해 주세요.",
        "Check your internet connection, then connect again."
      ),
      _ => "",
    };

  // Only the shown language is formatted: the line is read every frame while it counts down.
  [Pure]
  private string RetryingIn(int seconds) =>
    _l("ko", "en") == "ko"
      ? $"YouTube 요청 제한으로 {seconds / 60}:{seconds % 60:00} 뒤에 자동으로 다시 확인해요."
      : $"YouTube is limiting requests. Retrying in {seconds / 60}:{seconds % 60:00}.";

  // The replay switch's own words: they name what is saved, since a shared replay shows it.
  [Pure]
  public string Saving(bool ready, bool full) =>
    !ready ? _l("TUFReplay가 있으면 리플레이에 저장", "Replays save chat with TUFReplay")
    : full ? _l("이번 시도의 저장 한도에 도달", "This run's recording is full")
    : _l("이름·채팅을 리플레이에 저장", "Save names and chat in replays");

  [Pure]
  public string SavingHint(bool ready, bool saves, bool full)
  {
    if (!ready)
      return _l(
        "TUFReplay 1.4.1 이상을 켜면 채팅도 리플레이에 저장할 수 있어요",
        "Turn on TUFReplay 1.4.1 or later to save chat in replays"
      );
    if (full)
      return _l(
        "이번 시도는 더 저장하지 않아요. 다음 시도부터 다시 저장해요",
        "Nothing more is saved this run. The next run records again"
      );
    if (saves)
      return _l(
        "공유한 리플레이에는 시청자 이름과 채팅도 보여요. 모든 채팅 요소에 바로 적용돼요",
        "A shared replay shows viewers' names and messages. Applies to every chat element at once"
      );
    return _l("새 채팅은 리플레이에 저장하지 않아요", "New messages stay out of replays");
  }
}
