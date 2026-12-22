using ElementChat.Overlay.Body;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Editing.Window;

// The chat window: where the chat comes from, the two scenes, and what they show.
internal static class ChatWindow
{
  public static View Body(EditorViewModel<ChatSettings> vm, ChatStage stage) =>
    VStack(0, ConnectionPanel.Body(vm), ChatScenes.Body(vm), ChatFoot.Body(vm, stage))
      .Background(RoundedRectangle(ChatChrome.Corner).Fill(ChatChrome.Bar))
      .Overlay(RoundedRectangle(ChatChrome.Corner).Stroke(ChatChrome.Hair, 1).AllowsHitTesting(false))
      .Frame(maxWidth: float.PositiveInfinity, maxHeight: float.PositiveInfinity);
}
