using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Editing.Inspector;

// Where the rows go and how many: what decides the element's size, and how long a row stays.
internal static class LayoutTab
{
  public static View Body(EditorViewModel<ChatSettings> vm) =>
    VStack(
      spacing: 10,
      Slider(vm.L("너비", "Width"), Bind(() => vm.Settings.Width), 240, 900, step: 10),
      Slider(vm.L("높이", "Height"), Bind(() => vm.Settings.Height), 80, 1000, step: 10),
      Toggle(vm.L("높이 고정", "Fixed height"), Bind(() => vm.Settings.FixedHeight)),
      Slider(vm.L("메시지 간격", "Message gap"), Bind(() => vm.Settings.Spacing), 0, 16, step: 1),
      Picker(
        vm.L("정렬", "Side"),
        new[] { vm.L("왼쪽", "Left"), vm.L("오른쪽", "Right") },
        Bind(() => vm.Settings.Align)
      ),
      Toggle(vm.L("윗줄 흐리게", "Fade the top"), Bind(() => vm.Settings.FadeTop)),
      Toggle(vm.L("오래된 메시지 숨기기", "Hide old messages"), Bind(() => vm.Settings.HideOld)),
      Slider(vm.L("보이는 시간(초)", "Seconds shown"), Bind(() => vm.Settings.HideAfterSeconds), 5, 120, step: 5)
        .Disabled(() => !vm.Settings.HideOld)
    );
}
