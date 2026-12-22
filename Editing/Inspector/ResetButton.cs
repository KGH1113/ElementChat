using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Editing.Inspector;

// One step back to a new element's settings, whichever tab is open; undo brings the player's own back.
internal static class ResetButton
{
  public static View Body(EditorViewModel<ChatSettings> vm) =>
    Button(
      HStack(6, Image(Icon.Reset, 16), Text(vm.L("기본값으로 되돌리기", "Reset to defaults")).LineLimit(1)),
      () =>
      {
        ChatPresets.Reset(vm.Settings);
        vm.Notice(vm.L("기본값으로 되돌렸어요.", "Back to the defaults."));
      }
    );
}
