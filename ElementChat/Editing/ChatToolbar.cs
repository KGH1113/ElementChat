using ElementChat.Chat;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementKit.EditorParts;
using static ElementUI.UI;

namespace ElementChat.Editing;

/// <summary>
/// The bar over the layout editor's toolbar while the chat is selected: what
/// players change as they place it. Which side its rows sit on goes with which
/// side of the screen it stands on, and how many messages show is how tall it
/// is. Everything else is one press away on the editing screen.
/// </summary>
internal static class ChatToolbar
{
  public static View Body(EditorViewModel<ChatSettings> vm) =>
    Bar(
      Grip(),
      Picker("", new[] { vm.L("왼쪽", "Left"), vm.L("오른쪽", "Right") }, Bind(() => vm.Settings.Align))
        .Hint(vm.L("메시지가 붙는 쪽", "The side messages sit on")),
      Separator(),
      HStack(
          8,
          Text(vm.L("메시지", "Messages")).LineLimit(1),
          Stepper("", Bind(() => vm.Settings.Rows), 1, ChatLine.Capacity)
        )
        .Padding(new Insets(0, 6, 0, 2))
        .Hint(vm.L("한 번에 보이는 메시지 수", "Messages shown at once")),
      Separator(),
      GrowFromButton(),
      EditButton()
    );
}
