using ElementChat.Overlay.Look;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementKit.EditorParts;
using static ElementUI.UI;

namespace ElementChat.Editing.Inspector;

// How the words are set and what they are painted with, their edge included.
internal static class TextTab
{
  public static View Body(EditorViewModel<ChatSettings> vm) =>
    VStack(
      spacing: 10,
      FontPicker(vm.L("폰트", "Font"), Bind(() => vm.Settings.Font)),
      Slider(vm.L("크기", "Size"), Bind(() => vm.Settings.FontSize), 14, 40, step: 1),
      Toggle(vm.L("줄 수 제한", "Limit lines"), Bind(() => vm.Settings.LimitLines)),
      Stepper(vm.L("메시지당 최대 줄 수", "Lines per message"), Bind(() => vm.Settings.Lines), 1, ChatMeasures.MostLines)
        .Disabled(() => !vm.Settings.LimitLines),
      ColorPicker(vm.L("글자 색", "Text color"), Bind(() => vm.Settings.TextColor)),
      Slider(vm.L("외곽선", "Outline"), Bind(() => vm.Settings.Outline), 0, ChatMeasures.OutlineMax, step: .5f),
      ColorPicker(vm.L("외곽선 색", "Outline color"), Bind(() => vm.Settings.OutlineColor), gradient: false)
        .Disabled(() => vm.Settings.Outline <= 0)
    );
}
