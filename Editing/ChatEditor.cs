using System;
using ElementChat.Chat;
using ElementChat.Editing.Connection;
using ElementChat.Overlay.Body;
using ElementChat.Overlay.Look;
using ElementChat.Overlay.Settings;
using ElementChat.Session;
using ElementKit;
using ElementUI;
using static ElementKit.EditorParts;
using static ElementUI.UI;

namespace ElementChat.Editing;

/// <summary>
/// The chat element's editing screen, apart from the element so its names stay
/// ElementUI's. Two regions side by side under Element's header, each doing
/// one thing: on the left the chat itself, on the right what changes it.
/// </summary>
/// <remarks>
/// <para>
/// The left is a chat window. Its top bar is where the chat comes from
/// (<see cref="ConnectionPanel"/>). Its middle shows the element twice, on a
/// dark scene and on a bright one, since a game is both and a look that reads
/// on one may vanish on the other. Its bottom bar says what the scenes show,
/// the sample or the live chat, plays the sample arriving, and holds the
/// replay switch. Under the window are the looks, each drawn by the element
/// itself with the same three specimen messages, so players pick by what they
/// see; the one picked last is ringed.
/// </para>
/// <para>
/// The right is Element's property column: four tabs, one per part of a row
/// (where rows go, their words, their names, what is behind them), each a
/// plain list that shows whole, then the way back to the defaults. Every
/// control is bound to the settings, so each change shows on both scenes at
/// once and is one undo step. What the window's bars hold is the session's and
/// never part of undo.
/// </para>
/// </remarks>
internal static class ChatEditor
{
  private const float Unbounded = float.PositiveInfinity;

  // Element's editors: 32 units beside their content, which is never wider than 1600.
  private const float Margin = 32,
    ContentWidth = 1600;

  // Around a scene's preview: room at the top for Grow from, which is 40 tall and 12 from the corner.
  private static readonly Insets Scene = new(56, 16, 16, 16);

  public static View Body(EditorViewModel<ChatSettings> vm, ChatStage stage)
  {
    ChatStage.Editing = stage;
    return VStack(
        spacing: 12,
        Header(),
        HStack(
            20,
            VAlignment.Top,
            VStack(spacing: 12, Window(vm, stage), Looks(vm)).Frame(maxWidth: Unbounded, maxHeight: Unbounded),
            Inspector(
              Tabs(
                Tab("layout", vm.L("배치", "Layout"), () => LayoutTab(vm)),
                Tab("text", vm.L("글자", "Text"), () => TextTab(vm)),
                Tab("names", vm.L("이름", "Names"), () => NamesTab(vm)),
                Tab("background", vm.L("배경", "Bubble"), () => BackgroundTab(vm))
              ),
              ResetButton(vm)
            )
          )
          .Frame(maxWidth: Unbounded, maxHeight: Unbounded)
      )
      // As wide as Element's own editors lay their content out, margins apart, and centered on a wider screen.
      .Frame(maxWidth: ContentWidth, maxHeight: Unbounded, alignment: Alignment.Top)
      .Padding(new Insets(0, Margin, 20, Margin))
      .OnDispose(() =>
      {
        if (ReferenceEquals(ChatStage.Editing, stage))
          ChatStage.Editing = null;
      });
  }

  // ---- The chat window ----

  private static View Window(EditorViewModel<ChatSettings> vm, ChatStage stage) =>
    VStack(0, ConnectionPanel.Body(vm), Scenes(vm), Foot(vm, stage))
      .Background(RoundedRectangle(ChatChrome.Corner).Fill(ChatChrome.Bar))
      .Overlay(RoundedRectangle(ChatChrome.Corner).Stroke(ChatChrome.Hair, 1).AllowsHitTesting(false))
      .Frame(maxWidth: Unbounded, maxHeight: Unbounded);

  // The element on a dark game screen and on a bright one: Element's live preview, and a second one of the
  // same settings showing the same messages. Grow from stands over the first, as in Element's own editors,
  // and both scenes keep clear of it, so the two previews stand level.
  private static View Scenes(EditorViewModel<ChatSettings> vm) =>
    HStack(
        0,
        Preview()
          .Padding(Scene)
          .Background(Rectangle().Fill(ChatChrome.Night))
          .Overlay(GrowFromButton().Padding(12), Alignment.TopLeading),
        vm.Preview(ChatPresets.Mirror).Padding(Scene).Background(Rectangle().Fill(ChatChrome.Day))
      )
      .Frame(maxWidth: Unbounded, maxHeight: Unbounded);

  // What the scenes show, and what a replay keeps.
  private static View Foot(EditorViewModel<ChatSettings> vm, ChatStage stage)
  {
    Polled<bool> chat = vm.Poll(() => CurrentChat.Session.Display.Length != 0);
    Polled<bool> asked = vm.Poll(() => stage.Sample);
    Polled<bool> arriving = vm.Poll(() => stage.Playing);
    Polled<bool> replaying = vm.Poll(() => CurrentChat.Session.Playing);
    return HStack(
        8,
        HStack(
            0,
            // The sample shows whenever there is no chat, and whenever the player asks for it.
            Button(
                Text(vm.L("예시", "Sample"))
                  .Font(Font.Caption.Sized(13))
                  .LineLimit(1)
                  .Foreground(() => !chat.Value || asked.Value ? Colors.OnAccent : Colors.Foreground)
                  .Frame(height: 26),
                () => stage.ShowSample(),
                ButtonStyle.Plain
              )
              .ButtonStyle(
                new ButtonSurfaceStyle(
                  () => !chat.Value || asked.Value ? Colors.Accent : ChatChrome.None,
                  13,
                  new Insets(0, 14)
                )
              ),
            Button(
                Text(() => replaying.Value ? vm.L("리플레이", "Replay") : vm.L("실시간", "Live"))
                  .Font(Font.Caption.Sized(13))
                  .LineLimit(1)
                  .Foreground(() =>
                    chat.Value && !asked.Value ? Colors.OnAccent
                    : chat.Value ? Colors.Foreground
                    : Colors.Muted
                  )
                  .Frame(height: 26),
                () => stage.ShowLive(vm.Korean),
                ButtonStyle.Plain
              )
              .ButtonStyle(
                new ButtonSurfaceStyle(
                  () => chat.Value && !asked.Value ? Colors.Accent : ChatChrome.None,
                  13,
                  new Insets(0, 14)
                )
              )
              .Disabled(() => !chat.Value)
              .Hint(() =>
                chat.Value
                  ? ""
                  : vm.L("방송에 연결하면 실시간 채팅이 보여요", "Shows the stream's chat once one is connected")
              )
          )
          .Padding(2)
          .Background(Capsule().Fill(ChatChrome.Well))
          .Overlay(Capsule().Stroke(ChatChrome.Hair, 1).AllowsHitTesting(false)),
        Button(
            ZStack(If(() => arriving.Value, ChatChrome.StopMark, ChatChrome.PlayMark)).Frame(width: 30, height: 30),
            () => stage.Play(vm.Korean),
            ButtonStyle.Plain
          )
          .ButtonStyle(new ButtonSurfaceStyle(ChatChrome.Raised, 15))
          .Disabled(() => chat.Value && !asked.Value)
          .Hint(() =>
            arriving.Value
              ? vm.L("예시 멈추기", "Stop the sample")
              : vm.L("예시 메시지가 차례로 올라와요", "Plays the sample arriving, one message at a time")
          ),
        Spacer(),
        ReplaySwitch.Body(vm)
      )
      .Padding(new Insets(0, 10, 0, 12))
      .Frame(maxWidth: Unbounded, height: ChatChrome.FootHeight);
  }

  // ---- Looks ----

  // Five looks in a row under the window, each drawn with the element itself.
  private static View Looks(EditorViewModel<ChatSettings> vm) =>
    HStack(
      8,
      Look(vm, ChatPresets.OutlineLook, ChatPresets.Outline, vm.L("외곽선", "Outline")),
      Look(vm, ChatPresets.BubblesLook, ChatPresets.Bubbles, vm.L("말풍선", "Bubbles")),
      Look(vm, ChatPresets.TextOnlyLook, ChatPresets.TextOnly, vm.L("글자만", "Text only")),
      Look(vm, ChatPresets.LightLook, ChatPresets.Light, vm.L("밝게", "Light")),
      Look(vm, ChatPresets.ListLook, ChatPresets.List, vm.L("목록", "List"))
    );

  // One look: its small preview over its name. A click puts it on the element, as one undo step.
  private static View Look(EditorViewModel<ChatSettings> vm, int id, Action<ChatSettings> look, string name) =>
    Button(
        VStack(
            0,
            HAlignment.Leading,
            vm.Preview(settings =>
              {
                look(settings);
                ChatPresets.Thumbnail(settings);
              })
              .Frame(height: 76)
              .Padding(6)
              .Background(ChatChrome.Slate, 8),
            Text(name)
              .Font(Font.Caption.Sized(13))
              .LineLimit(1)
              .Foreground(() => vm.Settings.Look == id ? Colors.Accent : Colors.Foreground)
              .Padding(new Insets(7, 6, 4, 6))
          )
          .Frame(maxWidth: Unbounded, alignment: Alignment.TopLeading),
        () => look(vm.Settings),
        ButtonStyle.Plain
      )
      .ButtonStyle(new ButtonSurfaceStyle(ChatChrome.Tile, 12, new Insets(6)))
      .Overlay(
        RoundedRectangle(12)
          .Stroke(() => vm.Settings.Look == id ? Colors.Accent : ChatChrome.None, 1.5f)
          .AllowsHitTesting(false)
      )
      .Frame(maxWidth: Unbounded);

  // ---- The property column ----

  // Where the rows go and how many: what decides the element's size, and how long a row stays.
  private static View LayoutTab(EditorViewModel<ChatSettings> vm) =>
    VStack(
      spacing: 10,
      Slider(vm.L("너비", "Width"), Bind(() => vm.Settings.Width), 240, 900, step: 10),
      Stepper(vm.L("메시지 수", "Messages shown"), Bind(() => vm.Settings.Rows), 1, ChatLine.Capacity),
      Slider(vm.L("메시지 간격", "Message gap"), Bind(() => vm.Settings.Spacing), 0, 16, step: 1),
      Picker(
        vm.L("정렬", "Side"),
        new[] { vm.L("왼쪽", "Left"), vm.L("오른쪽", "Right") },
        Bind(() => vm.Settings.Align)
      ),
      Toggle(vm.L("긴 메시지는 두 줄로", "Wrap long messages"), Bind(() => vm.Settings.TwoLines)),
      Toggle(vm.L("윗줄 흐리게", "Fade the top"), Bind(() => vm.Settings.FadeTop)),
      Toggle(vm.L("오래된 메시지 숨기기", "Hide old messages"), Bind(() => vm.Settings.HideOld)),
      Slider(vm.L("보이는 시간(초)", "Seconds shown"), Bind(() => vm.Settings.HideAfterSeconds), 5, 120, step: 5)
        .Disabled(() => !vm.Settings.HideOld)
    );

  // How the words are set and what they are painted with, their edge included.
  private static View TextTab(EditorViewModel<ChatSettings> vm) =>
    VStack(
      spacing: 10,
      FontPicker(vm.L("폰트", "Font"), Bind(() => vm.Settings.Font)),
      Slider(vm.L("크기", "Size"), Bind(() => vm.Settings.FontSize), 14, 40, step: 1),
      ColorPicker(vm.L("글자 색", "Text color"), Bind(() => vm.Settings.TextColor)),
      Slider(vm.L("외곽선", "Outline"), Bind(() => vm.Settings.Outline), 0, ChatLook.OutlineMax, step: .5f),
      ColorPicker(vm.L("외곽선 색", "Outline color"), Bind(() => vm.Settings.OutlineColor), gradient: false)
        .Disabled(() => vm.Settings.Outline <= 0)
    );

  // Who wrote a message: where the name stands, what marks it, and its color, a viewer's first and each role's
  // under the switch that colors names by role. A role's color is its badge's too.
  private static View NamesTab(EditorViewModel<ChatSettings> vm) =>
    VStack(
      spacing: 10,
      Toggle(vm.L("이름 보이기", "Show names"), Bind(() => vm.Settings.ShowNames)),
      Picker(
          vm.L("이름 자리", "Name placement"),
          new[] { vm.L("이어서", "Inline"), vm.L("나란히", "Beside") },
          Bind(() => vm.Settings.Flow)
        )
        .Disabled(() => !vm.Settings.ShowNames),
      Toggle(vm.L("이름 뒤에 콜론", "Colon after names"), Bind(() => vm.Settings.Colon))
        .Disabled(() => !vm.Settings.ShowNames),
      Toggle(vm.L("역할 배지", "Role badges"), Bind(() => vm.Settings.Badges)).Disabled(() => !vm.Settings.ShowNames),
      ColorPicker(vm.L("이름 색", "Name color"), Bind(() => vm.Settings.NameColor), gradient: false)
        .Disabled(() => !vm.Settings.ShowNames),
      Toggle(vm.L("역할마다 다른 이름 색", "Color names by role"), Bind(() => vm.Settings.RoleColors))
        .Disabled(() => !vm.Settings.ShowNames),
      ColorPicker(vm.L("멤버", "Member"), Bind(() => vm.Settings.MemberColor), gradient: false)
        .Disabled(() => !vm.Settings.ShowNames || (!vm.Settings.RoleColors && !vm.Settings.Badges)),
      ColorPicker(vm.L("관리자", "Moderator"), Bind(() => vm.Settings.ModeratorColor), gradient: false)
        .Disabled(() => !vm.Settings.ShowNames || (!vm.Settings.RoleColors && !vm.Settings.Badges)),
      ColorPicker(vm.L("채널 주인", "Channel owner"), Bind(() => vm.Settings.OwnerColor), gradient: false)
        .Disabled(() => !vm.Settings.ShowNames || (!vm.Settings.RoleColors && !vm.Settings.Badges))
    );

  // What a row stands on: the bubble behind every row, then what a Super Chat adds to it.
  private static View BackgroundTab(EditorViewModel<ChatSettings> vm) =>
    VStack(
      spacing: 10,
      Toggle(vm.L("말풍선 보이기", "Show bubbles"), Bind(() => vm.Settings.ShowBackground)),
      ColorPicker(vm.L("말풍선 색", "Bubble color"), Bind(() => vm.Settings.Background))
        .Disabled(() => !vm.Settings.ShowBackground),
      Slider(vm.L("둥글기", "Rounding"), Bind(() => vm.Settings.Rounding), 0, 24, step: 2)
        .Disabled(() => !vm.Settings.ShowBackground && !vm.Settings.PaidPlate),
      Toggle(vm.L("너비 채우기", "Fill the width"), Bind(() => vm.Settings.Fill))
        .Disabled(() => !vm.Settings.ShowBackground),
      // With bubbles every Super Chat is tinted; without them it is the player's choice.
      Toggle(
          vm.L("슈퍼챗 강조", "Highlight Super Chats"),
          Binding.Create(() => vm.Settings.ShowBackground || vm.Settings.PaidPlate, on => vm.Settings.PaidPlate = on)
        )
        .Disabled(() => vm.Settings.ShowBackground),
      ColorPicker(vm.L("슈퍼챗 배경", "Super Chat tint"), Bind(() => vm.Settings.PaidBackground))
        .Disabled(() => !vm.Settings.ShowBackground && !vm.Settings.PaidPlate),
      ColorPicker(vm.L("슈퍼챗 금액", "Super Chat amount"), Bind(() => vm.Settings.PaidColor), gradient: false)
    );

  // One step back to a new element's settings, whichever tab is open; undo brings the player's own back.
  private static View ResetButton(EditorViewModel<ChatSettings> vm) =>
    Button(
      HStack(6, Image(Icon.Reset, 16), Text(vm.L("기본값으로 되돌리기", "Reset to defaults")).LineLimit(1)),
      () =>
      {
        ChatPresets.Reset(vm.Settings);
        vm.Notice(vm.L("기본값으로 되돌렸어요.", "Back to the defaults."));
      }
    );
}
