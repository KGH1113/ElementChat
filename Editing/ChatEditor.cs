using ElementChat.Editing.Inspector;
using ElementChat.Editing.Window;
using ElementChat.Overlay.Body;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementKit.EditorParts;
using static ElementUI.UI;

namespace ElementChat.Editing;

/// <summary>
/// The chat element's editing screen, apart from the element so its names stay
/// ElementUI's. Two regions side by side under Element's header, each doing
/// one thing: on the left the chat itself, on the right what changes it.
/// </summary>
/// <remarks>
/// <para>
/// The left is a chat window. Its top bar is where the chat comes from
/// (<see cref="ConnectionPanel"/>). Its middle shows the element twice, on a
/// dark scene and on a bright one, since a game is both and a look that reads
/// on one may vanish on the other. Its bottom bar says what the scenes show,
/// the sample or the live chat, plays the sample arriving, and holds the
/// replay switch. Under the window are the looks, each drawn by the element
/// itself with the same three specimen messages, so players pick by what they
/// see; the one picked last is ringed.
/// </para>
/// <para>
/// The right is Element's property column: four tabs, one per part of a row
/// (where rows go, their words, their names, what is behind them), each a
/// plain list that shows whole, then the way back to the defaults. Every
/// control is bound to the settings, so each change shows on both scenes at
/// once and is one undo step. What the window's bars hold is the session's and
/// never part of undo.
/// </para>
/// </remarks>
internal static class ChatEditor
{
  private const float Unbounded = float.PositiveInfinity;

  // Element's editors: 32 units beside their content, which is never wider than 1600.
  private const float Margin = 32,
    ContentWidth = 1600;

  public static View Body(EditorViewModel<ChatSettings> vm, ChatStage stage)
  {
    ChatStage.Editing = stage;
    return VStack(
        spacing: 12,
        Header(),
        HStack(
            20,
            VAlignment.Top,
            VStack(spacing: 12, ChatWindow.Body(vm, stage), LookStrip.Body(vm))
              .Frame(maxWidth: Unbounded, maxHeight: Unbounded),
            ChatInspector.Body(vm)
          )
          .Frame(maxWidth: Unbounded, maxHeight: Unbounded)
      )
      // As wide as Element's own editors lay their content out, margins apart, and centered on a wider screen.
      .Frame(maxWidth: ContentWidth, maxHeight: Unbounded, alignment: Alignment.Top)
      .Padding(new Insets(0, Margin, 20, Margin))
      .OnDispose(() =>
      {
        if (ReferenceEquals(ChatStage.Editing, stage))
          ChatStage.Editing = null;
      });
  }
}
