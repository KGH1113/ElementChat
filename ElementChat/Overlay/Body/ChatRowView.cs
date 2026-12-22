using ElementChat.Overlay.Feed;
using ElementChat.Overlay.Look;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Overlay.Body;

/// <summary>
/// One message on what it stands on, drawn inline or in parts, with its badge.
/// Everything it shows follows its row and the settings.
/// </summary>
internal sealed class ChatRowView
{
  private readonly ElementContext<ChatSettings> _element;
  private readonly ChatLineHeights _heights;
  private readonly ChatPane _pane;
  private readonly State<float> _head;
  private readonly int _lines;
  private readonly bool _inline;

  public ChatRowView(
    ElementContext<ChatSettings> element,
    ChatLineHeights heights,
    ChatPane pane,
    State<float> head,
    int lines,
    bool inline
  )
  {
    _element = element;
    _heights = heights;
    _pane = pane;
    _head = head;
    _lines = lines;
    _inline = inline;
  }

  // Without a message it takes no room.
  public View Row(ItemSlot<ChatRow> row) => If(() => row.Value.Shown, () => _pane.Fading(Shown(row), _head));

  private View Shown(ItemSlot<ChatRow> row) =>
    (_inline ? Run(row) : Parts(row))
      .Padding(() =>
        ChatMeasures.RowPadding(
          _element.Settings.FontSize,
          ChatRowStyle.Boxed(row.Value.Role, _element.Settings.ShowBackground, _element.Settings.PaidPlate)
        )
      )
      .Frame(
        maxWidth: () => _element.Settings.Fill ? float.PositiveInfinity : float.NaN,
        alignment: Alignment.Leading
      )
      .Background(Backdrop(row))
      .Padding(() => new Insets(row.Value.Top ? 0 : ChatMeasures.Gap(_element.Settings.Spacing), 0, 0, 0));

  // Inline: the whole row as one text, its lines wrapping under the name. The badge stands in the room the run
  // leaves at the start of its first line.
  private View Run(ItemSlot<ChatRow> row)
  {
    var text = new ChatRunText();
    View words = Edged(
        Text(() =>
          text.Read(
            row.Value,
            _element.Settings.ShowNames,
            _element.Settings.Colon,
            _element.Settings.Badges,
            ChatRowStyle.NameInk(row.Value.Role, _element.Settings),
            Painting.Solid(_element.Settings.PaidColor)
          )
        )
      )
      .RichText()
      .Foreground(() => _element.Settings.TextColor);
    return Lines(words).Overlay(Badge(row, false), Alignment.TopLeading);
  }

  // Beside: badge, name, amount and words side by side, each a text of its own.
  private View Parts(ItemSlot<ChatRow> row) =>
    HStack(0, VAlignment.Top, Badge(row, true), Name(row), Amount(row), Message(row));

  // Who wrote it, on one line and never more than its share of the row; nothing while names are off.
  private View Name(ItemSlot<ChatRow> row) =>
    Edged(Text(() => ChatWords.NameWords(row.Value.Name, _element.Settings.ShowNames, _element.Settings.Colon)))
      .LineLimit(1)
      .Foreground(() => ChatRowStyle.NameInk(row.Value.Role, _element.Settings))
      .Frame(maxWidth: () =>
        ChatMeasures.NameRoom(_element.Settings.Width, _element.Settings.FontSize, _element.Settings.ShowBackground)
      )
      .LayoutPriority(1);

  // A Super Chat's amount, in its own color; empty for every other message.
  private View Amount(ItemSlot<ChatRow> row) =>
    Edged(Text(() => row.Value.Amount))
      .LineLimit(1)
      .Foreground(() => _element.Settings.PaidColor)
      .Padding(() =>
        new Insets(0, ChatMeasures.AmountGap(row.Value, _element.Settings.ShowNames, _element.Settings.FontSize), 0, 0)
      )
      .LayoutPriority(1);

  private View Message(ItemSlot<ChatRow> row) =>
    Lines(Edged(Text(() => row.Value.Text)).Foreground(() => _element.Settings.TextColor))
      .Padding(() =>
        new Insets(0, ChatMeasures.MessageGap(row.Value, _element.Settings.ShowNames, _element.Settings.FontSize), 0, 0)
      );

  // The edge players set around every word.
  private View Edged(View words) =>
    words.TextOutline(() => _element.Settings.OutlineColor, () => ChatMeasures.Outline(_element.Settings.Outline));

  // Cut with an ellipsis after the lines players allow, or never.
  private View Lines(View words) =>
    _lines == 1
      ? words.LineLimit(1)
      : words
        .LineLimit(_lines)
        .Frame(
          maxHeight: () =>
            ChatMeasures.LinesLimit(_lines, _heights.One.Value, _heights.Two.Value, _element.Settings.FontSize),
          alignment: Alignment.TopLeading
        );

  // A member's, a moderator's or the owner's badge: a small rounded square in the role's color with a white
  // mark, in the middle of the row's first line. A viewer and a Super Chat have none, and it takes no room.
  private View Badge(ItemSlot<ChatRow> row, bool beside) =>
    Switch(
      () =>
        ChatRowStyle.BadgeOf(
          row.Value.Role,
          _element.Settings.Badges,
          _element.Settings.ShowNames && row.Value.Name.Length > 0
        ),
      role =>
        role == 0
          ? ZStack()
          : ZStack(
              RoundedRectangle(ChatMeasures.BadgeCorner).Fill(() => ChatRowStyle.BadgePaint(role, _element.Settings)),
              ChatBadgeMark.Body(_element, role)
            )
            .Frame(
              width: () => ChatMeasures.BadgeSide(_element.Settings.FontSize),
              height: () => ChatMeasures.BadgeSide(_element.Settings.FontSize)
            )
            .Padding(() =>
              new Insets(
                ChatMeasures.BadgeTop(_heights.One.Value, _element.Settings.FontSize),
                0,
                0,
                beside ? ChatMeasures.BadgeGap(_element.Settings.FontSize) : 0
              )
            )
    );

  // What a row stands on: the background players set behind every row, and a Super Chat's tint over it, or by
  // itself while only Super Chats keep a plate. A shape's corners are fixed when it is made, so each rounding
  // players pick is a shape of its own.
  private View Backdrop(ItemSlot<ChatRow> row) =>
    Switch(
      () =>
        ChatMeasures.Corner(
          _element.Settings.ShowBackground || _element.Settings.PaidPlate,
          _element.Settings.Rounding
        ),
      corner =>
        corner < 0
          ? ZStack()
          : ZStack(
            If(
              () => _element.Settings.ShowBackground,
              () => RoundedRectangle(corner).Fill(() => _element.Settings.Background)
            ),
            If(
              () => ChatRowStyle.Tinted(row.Value.Role, _element.Settings.ShowBackground, _element.Settings.PaidPlate),
              () => RoundedRectangle(corner).Fill(() => _element.Settings.PaidBackground)
            )
          )
    );
}
