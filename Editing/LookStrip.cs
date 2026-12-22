using System;
using ElementChat.Overlay.Body;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Editing;

// Five looks in a row under the window, each drawn with the element itself.
internal static class LookStrip
{
  private const float Unbounded = float.PositiveInfinity;

  public static View Body(EditorViewModel<ChatSettings> vm) =>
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
}
