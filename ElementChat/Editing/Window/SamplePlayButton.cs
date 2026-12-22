using ElementChat.Overlay.Body;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Editing.Window;

// Plays the sample arriving, or stops it; off while the scenes show the live chat.
internal static class SamplePlayButton
{
  public static View Body(EditorViewModel<ChatSettings> vm, ChatStage stage, StageStatus status)
  {
    Polled<bool> chat = status.HasChat;
    Polled<bool> asked = status.SampleAsked;
    Polled<bool> arriving = status.Arriving;
    return Button(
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
      );
  }
}
