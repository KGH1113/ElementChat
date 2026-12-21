using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat;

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
/// anything behind it.
/// </para>
/// <para>
/// The element keeps one size, its width and the height of every row full, so
/// it stays where players put it while messages come and go; with no chat it
/// draws nothing. A frame without a new message costs one poll that compares
/// references. A new message rewrites one row's words and moves the others
/// (<see cref="ChatFeed"/>); at most <see cref="ChatLine.Capacity"/> rows are
/// ever made, each when it first shows.
/// </para>
/// <para>
/// A viewer's words are never read as styling. Beside, rich text stays off.
/// Inline, the run needs tags for its colors, so every name and message is
/// written with the characters that could open one replaced (<see cref="ChatLook.Run"/>).
/// </para>
/// </remarks>
internal static class ChatBody
{
  // A badge's mark, whatever the badge's color.
  private static readonly UiColor Mark = UnityEngine.Color.white;

  public static View Body(ElementContext<ChatSettings> e, ChatStage stage)
  {
    ChatFeed feed = new();
    Polled<ChatShown> shown = e.Poll(() => Read(feed, e, stage));
    // A line and two lines of the row font, as layout measures them: what a message may take and what the element keeps.
    State<float> one = new(0);
    State<float> two = new(0);
    return Switch(
        () => ChatLook.Mode(e.Settings.Align, e.Settings.TwoLines, e.Settings.Flow),
        mode => Column(e, shown, one, two, (mode & 1) != 0, (mode & 2) != 0, (mode & 4) != 0)
      )
      .Background(Sizers(one, two), Alignment.TopLeading)
      .Font(() => ElementUI.Font.Custom(e.Settings.Font, ChatLook.Size(e.Settings.FontSize)));
  }

  // Once a frame. The game shows the session's chat and nothing else. Element's editors never hide a message as
  // old and always have something to place and style: a look's small preview its three specimen messages, the
  // editing screen what its stage shows, and any other preview the chat, or the sample while there is none.
  private static ChatShown Read(ChatFeed feed, ElementContext<ChatSettings> e, ChatStage stage)
  {
    ChatSettings settings = e.Settings;
    if (!e.IsPreview)
    {
      ChatLine[] chat = ChatSession.Display;
      long now = ChatSession.NowMs;
      long hideMs = ChatLook.HideMs(settings.HideOld, settings.HideAfterSeconds);
      if (hideMs > 0 && now >= feed.NextExpiry && !ChatSession.Playing)
        ChatSession.Expire();
      return feed.Read(chat, now, settings.Rows, hideMs, settings.FadeTop);
    }
    if (settings.Sample == ChatLook.Specimen)
      return feed.Read(ChatSamples.Specimen(e.Korean), 0, settings.Rows, 0, settings.FadeTop);
    if (settings.Sample == ChatLook.Mirror)
      stage = ChatStage.Editing ?? stage;
    return feed.Read(stage.Lines(e.Korean), 0, settings.Rows, 0, settings.FadeTop);
  }

  // The rows from the bottom up, on the side players pick, inside the size the element keeps.
  private static View Column(
    ElementContext<ChatSettings> e,
    Polled<ChatShown> shown,
    State<float> one,
    State<float> two,
    bool right,
    bool twoLines,
    bool inline
  ) =>
    VStack(
        0,
        right ? HAlignment.Trailing : HAlignment.Leading,
        ForEach(() => shown.Value.Rows, row => row.Key, row => Row(e, row, one, two, twoLines, inline))
      )
      .Frame(
        width: () => ChatLook.Width(e.Settings.Width),
        minHeight: () =>
          ChatLook.Height(
            e.Settings.Rows,
            twoLines,
            e.Settings.Spacing,
            e.Settings.FontSize,
            e.Settings.ShowBackground || e.Settings.PaidPlate,
            one.Value,
            two.Value
          ),
        alignment: right ? Alignment.BottomTrailing : Alignment.BottomLeading
      );

  // One message on what it stands on, fainter at the top of a full element. Without a message it takes no room.
  private static View Row(
    ElementContext<ChatSettings> e,
    ItemSlot<ChatRow> row,
    State<float> one,
    State<float> two,
    bool twoLines,
    bool inline
  ) =>
    If(
      () => row.Value.Shown,
      () =>
        (inline ? Run(e, row, one, two, twoLines) : Parts(e, row, one, two, twoLines))
          .Padding(() =>
            new Insets(
              ChatLook.PadV(
                e.Settings.FontSize,
                ChatLook.Boxed(row.Value.Role, e.Settings.ShowBackground, e.Settings.PaidPlate)
              ),
              ChatLook.PadH(
                e.Settings.FontSize,
                ChatLook.Boxed(row.Value.Role, e.Settings.ShowBackground, e.Settings.PaidPlate)
              )
            )
          )
          .Frame(maxWidth: () => e.Settings.Fill ? float.PositiveInfinity : float.NaN, alignment: Alignment.Leading)
          .Background(Backdrop(e, row))
          .Opacity(() => ChatLook.Dim(row.Value.Dim))
          .Padding(() => new Insets(row.Value.Top ? 0 : ChatLook.Gap(e.Settings.Spacing), 0, 0, 0))
    );

  // Inline: the whole row as one text, its lines wrapping under the name. The badge stands in the room the run
  // leaves at the start of its first line.
  private static View Run(
    ElementContext<ChatSettings> e,
    ItemSlot<ChatRow> row,
    State<float> one,
    State<float> two,
    bool twoLines
  )
  {
    var text = new ChatRunText();
    View words = Text(() =>
        text.Read(
          row.Value,
          e.Settings.ShowNames,
          e.Settings.Colon,
          e.Settings.Badges,
          ChatLook.NameInk(
            row.Value.Role,
            e.Settings.RoleColors,
            e.Settings.TextColor,
            Painting.Solid(e.Settings.NameColor),
            Painting.Solid(e.Settings.MemberColor),
            Painting.Solid(e.Settings.ModeratorColor),
            Painting.Solid(e.Settings.OwnerColor)
          ),
          Painting.Solid(e.Settings.PaidColor)
        )
      )
      .TextOutline(() => e.Settings.OutlineColor, () => ChatLook.Outline(e.Settings.Outline))
      .RichText()
      .Foreground(() => e.Settings.TextColor);
    words = twoLines
      ? words
        .LineLimit(2)
        .Frame(maxHeight: () => ChatLook.TwoLineLimit(two.Value, e.Settings.FontSize), alignment: Alignment.TopLeading)
      : words.LineLimit(1);
    return words.Overlay(Badge(e, row, one, false), Alignment.TopLeading);
  }

  // Beside: badge, name, amount and words side by side, each a text of its own.
  private static View Parts(
    ElementContext<ChatSettings> e,
    ItemSlot<ChatRow> row,
    State<float> one,
    State<float> two,
    bool twoLines
  ) =>
    HStack(0, VAlignment.Top, Badge(e, row, one, true), Name(e, row), Amount(e, row), Message(e, row, two, twoLines));

  // Who wrote it, on one line and never more than its share of the row; nothing while names are off.
  private static View Name(ElementContext<ChatSettings> e, ItemSlot<ChatRow> row) =>
    Text(() => ChatLook.NameWords(row.Value.Name, e.Settings.ShowNames, e.Settings.Colon))
      .TextOutline(() => e.Settings.OutlineColor, () => ChatLook.Outline(e.Settings.Outline))
      .LineLimit(1)
      .Foreground(() =>
        ChatLook.NameInk(
          row.Value.Role,
          e.Settings.RoleColors,
          e.Settings.TextColor,
          Painting.Solid(e.Settings.NameColor),
          Painting.Solid(e.Settings.MemberColor),
          Painting.Solid(e.Settings.ModeratorColor),
          Painting.Solid(e.Settings.OwnerColor)
        )
      )
      .Frame(maxWidth: () => ChatLook.NameRoom(e.Settings.Width, e.Settings.FontSize, e.Settings.ShowBackground))
      .LayoutPriority(1);

  // A Super Chat's amount, in its own color; empty for every other message.
  private static View Amount(ElementContext<ChatSettings> e, ItemSlot<ChatRow> row) =>
    Text(() => row.Value.Amount)
      .TextOutline(() => e.Settings.OutlineColor, () => ChatLook.Outline(e.Settings.Outline))
      .LineLimit(1)
      .Foreground(() => e.Settings.PaidColor)
      .Padding(() => new Insets(0, ChatLook.AmountGap(row.Value, e.Settings.ShowNames, e.Settings.FontSize), 0, 0))
      .LayoutPriority(1);

  // The words: cut with an ellipsis at one line, or wrapped onto a second and cut there.
  private static View Message(ElementContext<ChatSettings> e, ItemSlot<ChatRow> row, State<float> two, bool twoLines)
  {
    View words = Text(() => row.Value.Text)
      .TextOutline(() => e.Settings.OutlineColor, () => ChatLook.Outline(e.Settings.Outline))
      .Foreground(() => e.Settings.TextColor);
    words = twoLines
      ? words
        .LineLimit(2)
        .Frame(maxHeight: () => ChatLook.TwoLineLimit(two.Value, e.Settings.FontSize), alignment: Alignment.TopLeading)
      : words.LineLimit(1);
    return words.Padding(() =>
      new Insets(0, ChatLook.MessageGap(row.Value, e.Settings.ShowNames, e.Settings.FontSize), 0, 0)
    );
  }

  // A member's, a moderator's or the owner's badge: a small rounded square in the role's color with a white
  // mark, in the middle of the row's first line. A viewer and a Super Chat have none, and it takes no room.
  private static View Badge(ElementContext<ChatSettings> e, ItemSlot<ChatRow> row, State<float> one, bool beside) =>
    Switch(
      () => ChatLook.BadgeOf(row.Value.Role, e.Settings.Badges, e.Settings.ShowNames && row.Value.Name.Length > 0),
      role =>
        role == 0
          ? ZStack()
          : ZStack(
              RoundedRectangle(ChatLook.BadgeCorner)
                .Fill(() =>
                  ChatLook.RolePaint(role, e.Settings.MemberColor, e.Settings.ModeratorColor, e.Settings.OwnerColor)
                ),
              BadgeMark(e, role)
            )
            .Frame(
              width: () => ChatLook.BadgeSide(e.Settings.FontSize),
              height: () => ChatLook.BadgeSide(e.Settings.FontSize)
            )
            .Padding(() =>
              new Insets(
                ChatLook.BadgeTop(one.Value, e.Settings.FontSize),
                0,
                0,
                beside ? ChatLook.BadgeGap(e.Settings.FontSize) : 0
              )
            )
    );

  // What tells the roles apart without a letter of any alphabet: a member's diamond, a moderator's tick, the owner's dot.
  private static View BadgeMark(ElementContext<ChatSettings> e, int role) =>
    role == ChatLine.Moderator
      ? Image(Icon.Check, 12).Foreground(Mark).ScaleEffect(() => ChatLook.BadgeScale(e.Settings.FontSize))
      : (role == ChatLine.Owner ? Circle() : Rectangle())
        .Fill(Mark)
        .Frame(
          width: () => ChatLook.BadgeMark(e.Settings.FontSize),
          height: () => ChatLook.BadgeMark(e.Settings.FontSize)
        )
        .RotationEffect(role == ChatLine.Member ? 45 : 0);

  // What a row stands on: the background players set behind every row, and a Super Chat's tint over it, or by
  // itself while only Super Chats keep a plate. A shape's corners are fixed when it is made, so each rounding
  // players pick is a shape of its own.
  private static View Backdrop(ElementContext<ChatSettings> e, ItemSlot<ChatRow> row) =>
    Switch(
      () => ChatLook.Corner(e.Settings.ShowBackground || e.Settings.PaidPlate, e.Settings.Rounding),
      corner =>
        corner < 0
          ? ZStack()
          : ZStack(
            If(() => e.Settings.ShowBackground, () => RoundedRectangle(corner).Fill(() => e.Settings.Background)),
            If(
              () => ChatLook.Tinted(row.Value.Role, e.Settings.ShowBackground, e.Settings.PaidPlate),
              () => RoundedRectangle(corner).Fill(() => e.Settings.PaidBackground)
            )
          )
    );

  // Never drawn: layout places them, which tells how tall one and two lines are in the row font.
  private static View Sizers(State<float> one, State<float> two) =>
    ZStack(
        Alignment.TopLeading,
        Text(ChatLook.OneLineSample).LineLimit(1).OnGeometryChange(frame => one.Value = frame.Height),
        Text(ChatLook.TwoLineSample).LineLimit(2).OnGeometryChange(frame => two.Value = frame.Height)
      )
      .Hidden();
}
