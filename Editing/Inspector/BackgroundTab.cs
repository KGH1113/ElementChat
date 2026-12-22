using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementKit.EditorParts;
using static ElementUI.UI;

namespace ElementChat.Editing.Inspector;

// What a row stands on: the bubble behind every row, then what a Super Chat adds to it.
internal static class BackgroundTab
{
  public static View Body(EditorViewModel<ChatSettings> vm) =>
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
}
