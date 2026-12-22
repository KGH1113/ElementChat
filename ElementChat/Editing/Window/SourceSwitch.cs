using ElementChat.Overlay.Body;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Editing.Window;

// Sample | Live: what the scenes show.
internal static class SourceSwitch
{
  public static View Body(EditorViewModel<ChatSettings> vm, ChatStage stage, StageStatus status)
  {
    Polled<bool> chat = status.HasChat;
    Polled<bool> asked = status.SampleAsked;
    Polled<bool> replaying = status.Replaying;
    return HStack(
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
      .Overlay(Capsule().Stroke(ChatChrome.Hair, 1).AllowsHitTesting(false));
  }
}
