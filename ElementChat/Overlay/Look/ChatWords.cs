using System.Text;
using ElementChat.Overlay.Feed;
using UnityEngine;

namespace ElementChat.Overlay.Look;

/// <summary>
/// A row's words as they are written: the name as a text of its own, or the
/// whole row as one run for a text that reads tags. Whatever a viewer typed is
/// written so it can't be read as a tag.
/// </summary>
[ElementUI.Pure]
internal static class ChatWords
{
  // In an inline run, the room a badge takes before the name: its side and the gap after it, in text sizes.
  private const string BadgeRoom = "<space=1.14em>";

  private const string HexDigits = "0123456789ABCDEF";

  // An inline run while it is put together; only the game thread writes rows.
  private static readonly StringBuilder Words = new(160);

  /// <summary>A name as its own text: nothing while names are off, a colon after it when players want one.</summary>
  public static string NameWords(string name, bool names, bool colon) =>
    !names || name.Length == 0 ? ""
    : colon ? name + " :"
    : name;

  /// <summary>
  /// A row as one run of words: room for the badge, the name in
  /// <paramref name="nameInk"/> with its colon, a Super Chat's amount in
  /// <paramref name="amountInk"/>, then the message in the text's own color.
  /// </summary>
  public static string Run(ChatRow row, bool names, bool colon, bool badges, Color nameInk, Color amountInk)
  {
    Words.Clear();
    string name = names ? row.Name : "";
    string amount = row.Amount;
    if (ChatRowStyle.BadgeOf(row.Role, badges, name.Length > 0) != 0)
      Words.Append(BadgeRoom);
    int start = Words.Length;
    // An amount already stands between a Super Chat's name and its words.
    Colored(name, nameInk, colon && amount.Length == 0 ? " :" : "", start);
    Colored(amount, amountInk, "", start);
    if (row.Text.Length > 0)
    {
      Space(start);
      Plain(row.Text);
    }
    return Words.ToString();
  }

  // A part of the run in a color of its own; nothing for an empty one.
  private static void Colored(string part, Color color, string after, int start)
  {
    if (part.Length == 0)
      return;
    Space(start);
    Tint(color);
    Plain(part);
    Words.Append(after).Append("</color>");
  }

  // Between two parts; none before the first.
  private static void Space(int start)
  {
    if (Words.Length > start)
      Words.Append(' ');
  }

  // Opens a color tag: <color=#RRGGBBAA>.
  private static void Tint(Color color)
  {
    Color32 ink = color;
    Words.Append("<color=#");
    Hex(ink.r);
    Hex(ink.g);
    Hex(ink.b);
    Hex(ink.a);
    Words.Append('>');
  }

  private static void Hex(byte value) => Words.Append(HexDigits[value >> 4]).Append(HexDigits[value & 15]);

  // A viewer's words where tags are read: nothing in them opens a tag, starts an escape or breaks the line.
  // ChatText.Clean already wrote them this way; a run never relies on it.
  private static void Plain(string words)
  {
    foreach (char letter in words)
      Words.Append(
        letter == '<' ? '‹'
        : letter == '>' ? '›'
        : letter == '\\' ? '＼'
        : letter < ' ' ? ' '
        : letter
      );
  }
}
