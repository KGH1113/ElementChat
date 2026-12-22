using ElementChat.Overlay.Feed;
using ElementChat.Overlay.Look;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Overlay.Body;

/// <summary>
/// The chat as players see it, apart from the element so its names stay
/// ElementUI's: no panel and no header, only the newest messages one under
/// another, the latest at the bottom, each as wide as its words.
/// </summary>
/// <remarks>
/// <para>
/// A row is drawn one of two ways (<see cref="ChatSettings.Flow"/>). Inline, a
/// badge, the name, a colon and the message are one run of words that wraps
/// under the name, as a stream's chat reads. Beside, the name keeps a column
/// of its own and the message wraps in the room after it, as the looks from
/// before the Outline look do. Either way every word may have an edge
/// (<see cref="ChatSettings.Outline"/>), so it reads on a bright scene without
/// anything behind it (<see cref="ChatRowView"/>).
/// </para>
/// <para>
/// The element keeps its width, and its height too unless players let it follow
/// the messages (<see cref="ChatPane"/>). A frame without a new message costs one poll that compares
/// references (<see cref="ChatPoll"/>). A new message rewrites one row's words and moves the others
/// (<see cref="ChatSlots"/>); at most <see cref="Chat.ChatLine.Capacity"/> rows are
/// ever made, each when it first shows.
/// </para>
/// <para>
/// A viewer's words are never read as styling. Beside, rich text stays off.
/// Inline, the run needs tags for its colors, so every name and message is
/// written with the characters that could open one replaced (<see cref="ChatWords"/>).
/// </para>
/// </remarks>
internal static class ChatBody
{
  // What decides how the column is built, as bits of the mode it is built again for.
  private const int RightBit = 1,
    InlineBit = 2,
    LinesStep = 4;

  public static View Body(ElementContext<ChatSettings> e, ChatStage stage)
  {
    ChatPoll poll = new(stage);
    Polled<ChatShown> shown = e.Poll(() => poll.Read(e.Settings, e.IsPreview, e.Korean));
    ChatLineHeights heights = new();
    return Switch(
        () => Mode(e.Settings.Align, e.Settings.Lines, e.Settings.LimitLines, e.Settings.Flow),
        mode => Column(shown, e, heights, mode / LinesStep, (mode & InlineBit) != 0, (mode & RightBit) != 0)
      )
      .Background(heights.Sizers(), Alignment.TopLeading)
      .Font(() => ElementUI.Font.Custom(e.Settings.Font, ChatMeasures.Size(e.Settings.FontSize)));
  }

  [ElementUI.Pure]
  private static int Mode(int align, int lines, bool limit, int flow) =>
    (align == 1 ? RightBit : 0) | (flow == ChatFlow.Inline ? InlineBit : 0) | (ChatMeasures.Lines(lines, limit) * LinesStep);

  private static View Column(
    Polled<ChatShown> shown,
    ElementContext<ChatSettings> e,
    ChatLineHeights heights,
    int lines,
    bool inline,
    bool right
  )
  {
    var pane = new ChatPane(e);
    // Nothing stands above the messages.
    State<float> head = new(0);
    var rows = new ChatRowView(e, heights, pane, head, lines, inline);
    return pane
      .Body(
        VStack(
            0,
            right ? HAlignment.Trailing : HAlignment.Leading,
            ForEach(() => shown.Value.Rows, row => row.Key, row => rows.Row(row))
          )
          .Frame(
            width: () => ChatMeasures.Width(e.Settings.Width),
            alignment: right ? Alignment.BottomTrailing : Alignment.BottomLeading
          ),
        head,
        right
      )
      .Frame(
        width: () => ChatMeasures.Width(e.Settings.Width),
        minHeight: () => 1f,
        alignment: right ? Alignment.BottomTrailing : Alignment.BottomLeading
      );
  }
}
