using ElementChat.Overlay.Body;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementKit.EditorParts;
using static ElementUI.UI;

namespace ElementChat.Editing.Window;

// The element on a dark game screen and on a bright one: Element's live preview, and a second one of the
// same settings showing the same messages. Grow from stands over the first, as in Element's own editors,
// and both scenes keep clear of it, so the two previews stand level.
internal static class ChatScenes
{
  // Around a scene's preview: room at the top for Grow from, which is 40 tall and 12 from the corner.
  private static readonly Insets Scene = new(56, 16, 16, 16);

  public static View Body(EditorViewModel<ChatSettings> vm) =>
    HStack(
        0,
        Preview()
          .Padding(Scene)
          .Background(Rectangle().Fill(ChatChrome.Night))
          .Overlay(GrowFromButton().Padding(12), Alignment.TopLeading),
        vm.Preview(ChatPresets.Mirror).Padding(Scene).Background(Rectangle().Fill(ChatChrome.Day))
      )
      .Frame(maxWidth: float.PositiveInfinity, maxHeight: float.PositiveInfinity);
}
