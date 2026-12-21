using System.Text;
using ElementKit;
using UnityEngine;

namespace ElementChat;

/// <summary>
/// The element's measures and colors, worked out from what players set. Each
/// reads only what it is given, so the body's expressions may call it
/// (<c>[Pure]</c>). Everything follows the text size, so a larger font gets
/// more room around its words rather than the same few units.
/// </summary>
[ElementUI.Pure]
internal static class ChatLook
{
  /// <summary>A line as tall as any the chat writes: Latin and Hangul, which may come from different fonts.</summary>
  public const string OneLineSample = "Ag가";

  public const string TwoLineSample = "Ag가\nAg가";

  /// <summary><see cref="ChatSettings.Flow"/>: the name and its message as one run of words.</summary>
  public const int Inline = 0;

  /// <summary><see cref="ChatSettings.Flow"/>: the name in a column of its own beside its message.</summary>
  public const int Beside = 1;

  /// <summary><see cref="ChatSettings.Sample"/>: a look's small preview shows the three specimen messages.</summary>
  public const int Specimen = 1;

  /// <summary><see cref="ChatSettings.Sample"/>: the editing screen's second scene shows what its first does.</summary>
  public const int Mirror = 2;

  /// <summary>The widest edge Element draws around words, in percent of their size.</summary>
  public const float OutlineMax = 5;

  /// <summary>A badge's corners. A shape's corners are fixed when it is made, so they don't follow the text size.</summary>
  public const float BadgeCorner = 4;

  // In an inline run, the room a badge takes before the name: its side and the gap after it, in text sizes.
  private const string BadgeRoom = "<space=1.14em>";

  private const float DefaultSize = 20;
  private const string HexDigits = "0123456789ABCDEF";

  // An inline run while it is put together; only the game thread writes rows.
  private static readonly StringBuilder Words = new(160);

  /// <summary>The text size, kept to what draws well whatever a saved layout holds.</summary>
  public static float Size(float size) => Kept(size, DefaultSize, 8, 96);

  public static float Width(float width) => Kept(width, 460, 120, 2400);

  public static int Rows(int rows) => Mathf.Clamp(rows, 1, ChatLine.Capacity);

  /// <summary>Between two rows.</summary>
  public static float Gap(float spacing) => Mathf.Round(Kept(spacing, 6, 0, 64));

  /// <summary>The edge around words in percent of their size; 0 draws none.</summary>
  public static float Outline(float percent) => Kept(percent, 0, 0, OutlineMax);

  /// <summary>Whether a row stands on something: every row while backgrounds show, a Super Chat's while its plate does.</summary>
  public static bool Boxed(int role, bool background, bool paidPlate) =>
    background || (paidPlate && role == ChatLine.Paid);

  /// <summary>Whether a Super Chat's tint shows on the row.</summary>
  public static bool Tinted(int role, bool background, bool paidPlate) =>
    role == ChatLine.Paid && (background || paidPlate);

  /// <summary>Beside a row's words, inside what it stands on; none without, so the words start at the element's edge as Element's texts do.</summary>
  public static float PadH(float size, bool boxed) => boxed ? Mathf.Round(Size(size) * .6f) : 0;

  /// <summary>Above and below a row's words, inside what it stands on.</summary>
  public static float PadV(float size, bool boxed) => boxed ? Mathf.Round(Size(size) * .3f) : 0;

  /// <summary>Between a name, an amount and the message.</summary>
  public static float Between(float size) => Mathf.Round(Size(size) * .4f);

  /// <summary>The most a name takes of its row, so a long one leaves the message its room.</summary>
  public static float NameRoom(float width, float size, bool background) =>
    Mathf.Max(Size(size) * 3, Mathf.Floor((Width(width) - 2 * PadH(size, background)) * .42f));

  /// <summary>Before an amount: a gap when a name stands before it.</summary>
  public static float AmountGap(ChatRow row, bool names, float size) =>
    names && row.Name.Length > 0 && row.Amount.Length > 0 ? Between(size) : 0;

  /// <summary>Before a message: a gap when a name or an amount stands before it.</summary>
  public static float MessageGap(ChatRow row, bool names, float size) =>
    row.Text.Length > 0 && ((names && row.Name.Length > 0) || row.Amount.Length > 0) ? Between(size) : 0;

  /// <summary>
  /// The most a two-line message is tall: two lines as measured in the font
  /// (<paramref name="measured"/>), or room enough for them before the first layout measured any.
  /// </summary>
  public static float TwoLineLimit(float measured, float size) => measured > 0 ? measured : Mathf.Ceil(Size(size) * 3);

  /// <summary>
  /// The height the element keeps: every row full, so it stays where players
  /// put it while messages come and go. <paramref name="one"/> and
  /// <paramref name="two"/> are a line and two lines as measured in the font, 0 before the first layout.
  /// </summary>
  public static float Height(int rows, bool twoLines, float spacing, float size, bool background, float one, float two)
  {
    int count = Rows(rows);
    float words =
      twoLines ? (two > 0 ? two : Mathf.Ceil(Size(size) * 2.6f))
      : one > 0 ? one
      : Mathf.Ceil(Size(size) * 1.3f);
    return count * (words + 2 * PadV(size, background)) + (count - 1) * Gap(spacing);
  }

  /// <summary>Which column draws: bit 0 the rows sit on the right, bit 1 a message may take two lines, bit 2 names run inline.</summary>
  public static int Mode(int align, bool twoLines, int flow) =>
    (align == 1 ? 1 : 0) | (twoLines ? 2 : 0) | (flow == Inline ? 4 : 0);

  /// <summary>The corners of what a row stands on in whole units, kept even so few shapes are ever made; -1 when no row stands on anything.</summary>
  public static int Corner(bool show, float rounding) =>
    show ? Mathf.RoundToInt(Kept(rounding, 12, 0, 48) * .5f) * 2 : -1;

  /// <summary>How long a message shows in milliseconds; 0 keeps them.</summary>
  public static long HideMs(bool hide, float seconds) =>
    hide && seconds > 0 ? (long)(Mathf.Min(seconds, 86400) * 1000) : 0;

  /// <summary>
  /// A name's color: a Super Chat's in the message color, so it is as clear as
  /// its words; the others by role when players color them, else as a viewer's.
  /// </summary>
  public static Color NameInk(
    int role,
    bool byRole,
    Color text,
    Color name,
    Color member,
    Color moderator,
    Color owner
  ) =>
    role == ChatLine.Paid ? text
    : !byRole ? name
    : role == ChatLine.Owner ? owner
    : role == ChatLine.Moderator ? moderator
    : role == ChatLine.Member ? member
    : name;

  /// <summary>How clear a row is: the topmost of a full element the faintest (<see cref="ChatRow.Dim"/>).</summary>
  public static float Dim(int dim) =>
    dim == 2 ? .36f
    : dim == 1 ? .7f
    : 1;

  // ---- Badges ----

  /// <summary>The role whose badge a row shows: a member's, a moderator's or the owner's beside a shown name; 0 for none.</summary>
  public static int BadgeOf(int role, bool badges, bool named) =>
    badges && named && role >= ChatLine.Member && role <= ChatLine.Owner ? role : 0;

  /// <summary>A badge's side.</summary>
  public static float BadgeSide(float size) => Mathf.Round(Size(size) * .84f);

  /// <summary>Between a badge and the name after it, where they stand side by side.</summary>
  public static float BadgeGap(float size) => Mathf.Round(Size(size) * .3f);

  /// <summary>
  /// Above a badge, so it sits in the middle of its row's first line:
  /// <paramref name="line"/> is a line as measured in the font, 0 before the first layout.
  /// </summary>
  public static float BadgeTop(float line, float size) =>
    Mathf.Max(0, Mathf.Round(((line > 0 ? line : Mathf.Ceil(Size(size) * 1.3f)) - BadgeSide(size)) * .5f));

  /// <summary>The white mark in a badge: a member's diamond and the owner's dot are this wide.</summary>
  public static float BadgeMark(float size) => Mathf.Round(BadgeSide(size) * .42f);

  /// <summary>How much a moderator's tick, drawn for a badge 17 units wide, grows with the text.</summary>
  public static float BadgeScale(float size) => BadgeSide(size) / 17f;

  /// <summary>The paint of a role's badge.</summary>
  public static Paint RolePaint(int role, Paint member, Paint moderator, Paint owner) =>
    role == ChatLine.Owner ? owner
    : role == ChatLine.Moderator ? moderator
    : member;

  // ---- Words ----

  /// <summary>A name as its own text: nothing while names are off, a colon after it when players want one.</summary>
  public static string NameWords(string name, bool names, bool colon) =>
    !names || name.Length == 0 ? ""
    : colon ? name + " :"
    : name;

  /// <summary>
  /// A row as one run of words for a text that reads tags: room for the badge,
  /// the name in <paramref name="nameInk"/> with its colon, a Super Chat's
  /// amount in <paramref name="amountInk"/>, then the message in the text's own
  /// color. Whatever a viewer typed is written so it can't be read as a tag.
  /// </summary>
  public static string Run(ChatRow row, bool names, bool colon, bool badges, Color nameInk, Color amountInk)
  {
    StringBuilder run = Words;
    run.Clear();
    string name = names ? row.Name : "";
    string amount = row.Amount;
    string text = row.Text;
    bool said = false;
    if (BadgeOf(row.Role, badges, name.Length > 0) != 0)
      run.Append(BadgeRoom);
    if (name.Length > 0)
    {
      Tint(run, nameInk);
      Plain(run, name);
      // An amount already stands between a Super Chat's name and its words.
      if (colon && amount.Length == 0)
        run.Append(" :");
      run.Append("</color>");
      said = true;
    }
    if (amount.Length > 0)
    {
      if (said)
        run.Append(' ');
      Tint(run, amountInk);
      Plain(run, amount);
      run.Append("</color>");
      said = true;
    }
    if (text.Length > 0)
    {
      if (said)
        run.Append(' ');
      Plain(run, text);
    }
    return run.ToString();
  }

  // Opens a color tag: <color=#RRGGBBAA>.
  private static void Tint(StringBuilder run, Color color)
  {
    Color32 ink = color;
    run.Append("<color=#");
    Hex(run, ink.r);
    Hex(run, ink.g);
    Hex(run, ink.b);
    Hex(run, ink.a);
    run.Append('>');
  }

  private static void Hex(StringBuilder run, byte value) =>
    run.Append(HexDigits[value >> 4]).Append(HexDigits[value & 15]);

  // A viewer's words where tags are read: nothing in them opens a tag, starts an escape or breaks the line.
  // ChatText.Clean already wrote them this way; a run never relies on it.
  private static void Plain(StringBuilder run, string words)
  {
    foreach (char letter in words)
      run.Append(
        letter == '<' ? '‹'
        : letter == '>' ? '›'
        : letter == '\\' ? '＼'
        : letter < ' ' ? ' '
        : letter
      );
  }

  // A number from a saved layout: its default when it isn't one, else within its limits.
  private static float Kept(float value, float fallback, float min, float max) =>
    float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);
}

// Each mounted row owns one result. A message can move into the two faded
// positions without changing its words. Formatting the same line again would
// allocate a string on every such move. Only text inputs participate in the key.
internal sealed class ChatRunText
{
  private ChatLine _line;
  private bool _names,
    _colon,
    _badges;
  private Color _name,
    _amount;
  private string _text;

  [ElementUI.Pure]
  public string Read(ChatRow row, bool names, bool colon, bool badges, Color name, Color amount)
  {
    if (
      _text == null
      || !ReferenceEquals(_line, row.Line)
      || _names != names
      || _colon != colon
      || _badges != badges
      || !_name.Equals(name)
      || !_amount.Equals(amount)
    )
    {
      _line = row.Line;
      _names = names;
      _colon = colon;
      _badges = badges;
      _name = name;
      _amount = amount;
      _text = ChatLook.Run(row, names, colon, badges, name, amount);
    }
    return _text;
  }
}
