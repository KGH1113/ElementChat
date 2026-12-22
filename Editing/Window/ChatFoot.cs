using ElementChat.Editing.Connection;
using ElementChat.Overlay.Body;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Editing.Window;

// The window's bottom bar: what the scenes show, and what a replay keeps.
internal static class ChatFoot
{
  public static View Body(EditorViewModel<ChatSettings> vm, ChatStage stage)
  {
    var status = StageStatus.Poll(vm, stage);
    return HStack(
        8,
        SourceSwitch.Body(vm, stage, status),
        SamplePlayButton.Body(vm, stage, status),
        Spacer(),
        ReplaySwitch.Body(vm)
      )
      .Padding(new Insets(0, 10, 0, 12))
      .Frame(maxWidth: float.PositiveInfinity, height: ChatChrome.FootHeight);
  }
}
