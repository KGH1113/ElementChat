using ElementChat.Chat;
using ElementChat.Overlay.Feed;
using ElementUI;
using UnityEngine;

namespace ElementChat.Overlay.Look;

/// <summary>
/// The element's sizes and gaps, worked out from what players set: each number
/// from a saved layout is kept within what draws well. Each reads only what it
/// is given, so the body's expressions may call it (<c>[Pure]</c>). Everything
/// follows the text size, so a larger font gets more room around its words
/// rather than the same few units.
/// </summary>
[ElementUI.Pure]
internal static class ChatMeasures
{
  /// <summary>The widest edge Element draws around words, in percent of their size.</summary>
  public const float OutlineMax = 5;

  public const int MostLines = 20;

  /// <summary>A badge's corners. A shape's corners are fixed when it is made, so they don't follow the text size.</summary>
  public const float BadgeCorner = 4;

  private const float DefaultSize = 20;

  /// <summary>The text size, kept to what draws well whatever a saved layout holds.</summary>
  public static float Size(float size) => Kept(size, DefaultSize, 8, 96);

  public static float Width(float width) => Kept(width, 460, 120, 2400);

  /// <summary>How tall the element is, or may grow.</summary>
  public static float Height(float height) => Kept(height, 240, 40, 2400);

  /// <summary>As many messages as could fit that height if each took one line: more are never drawn.</summary>
  public static int MostRows(float height, float size) =>
    Mathf.Clamp(Mathf.CeilToInt(Height(height) / (Size(size) * 1.2f)) + 1, 1, ChatLine.Capacity);

  /// <summary>
  /// Room around the messages inside what cuts them off, so the edge around words at a side is not cut with them.
  /// </summary>
  public static float CutRoom(float size) => Mathf.Ceil(Size(size) * .2f);

  /// <summary>Between two rows.</summary>
  public static float Gap(float spacing) => Mathf.Round(Kept(spacing, 6, 0, 64));

  /// <summary>The edge around words in percent of their size; 0 draws none.</summary>
  public static float Outline(float percent) => Kept(percent, 0, 0, OutlineMax);

  /// <summary>Beside a row's words, inside what it stands on; none without, so the words start at the element's edge as Element's texts do.</summary>
  public static float PadH(float size, bool boxed) => boxed ? Mathf.Round(Size(size) * .6f) : 0;

  /// <summary>Above and below a row's words, inside what it stands on.</summary>
  public static float PadV(float size, bool boxed) => boxed ? Mathf.Round(Size(size) * .3f) : 0;

  /// <summary>Around a row's words, inside what it stands on.</summary>
  public static Insets RowPadding(float size, bool boxed) => new(PadV(size, boxed), PadH(size, boxed));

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

  /// <summary>0 for as many as a message needs.</summary>
  public static int Lines(int lines, bool limit) => limit ? Mathf.Clamp(lines, 1, MostLines) : 0;

  /// <summary>
  /// The most a message of <paramref name="lines"/> lines is tall, from one and two lines as measured in the
  /// font, or room enough before the first layout measured any. No limit for 0.
  /// </summary>
  public static float LinesLimit(int lines, float one, float two, float size) =>
    lines == 0 ? float.NaN
    : one > 0 && two > one ? one + (lines - 1) * (two - one) + .5f
    : Mathf.Ceil(Size(size) * 1.5f * lines);

  /// <summary>The corners of what a row stands on in whole units, kept even so few shapes are ever made; -1 when no row stands on anything.</summary>
  public static int Corner(bool show, float rounding) =>
    show ? Mathf.RoundToInt(Kept(rounding, 12, 0, 48) * .5f) * 2 : -1;

  // ---- Badges ----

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

  // A number from a saved layout: its default when it isn't one, else within its limits.
  private static float Kept(float value, float fallback, float min, float max) =>
    float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);
}
