using ElementChat.Editing;
using ElementChat.Overlay.Body;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;

namespace ElementChat.Overlay;

/// <summary>
/// A stream's live chat on the overlay. Element finds it, places it and saves
/// its <see cref="ChatSettings"/>; it only reads the session's chat
/// (<see cref="IChatSession.Display"/>), so nothing else in the mod touches this class.
/// </summary>
[Element(ChatElement.Key, "YouTube 실시간 채팅", "YouTube live chat", Scales = true)]
public sealed class ChatElement : OverlayElement<ChatSettings>
{
  internal const string Key = "youtube-chat";

  // Element makes the editing screen on the element whose body is its preview, so both read one stage.
  private readonly ChatStage _stage = new();

  protected override View Body(ElementContext<ChatSettings> e) => ChatBody.Body(e, _stage);

  protected override View Toolbar(EditorViewModel<ChatSettings> vm) => ChatToolbar.Body(vm);

  protected override View Editor(EditorViewModel<ChatSettings> vm) => ChatEditor.Body(vm, _stage);
}
