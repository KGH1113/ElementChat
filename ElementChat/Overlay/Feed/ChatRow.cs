using System;
using ElementChat.Chat;

namespace ElementChat.Overlay.Feed;

/// <summary>
/// One row of the element: the view it keeps (<see cref="Key"/>) and the
/// message in it now, or none. Its members read only the row, so a body's
/// expressions read them straight; without a message they answer empty.
/// </summary>
internal readonly struct ChatRow : IEquatable<ChatRow>
{
  /// <summary>Which of the element's row views shows it: 0 to <see cref="ChatLine.Capacity"/> - 1.</summary>
  public readonly int Key;

  /// <summary>The message; null while the row shows nothing.</summary>
  public readonly ChatLine Line;

  /// <summary>The oldest message shown: nothing is above it, so it keeps no gap there.</summary>
  public readonly bool Top;

  public ChatRow(int key, ChatLine line, bool top)
  {
    Key = key;
    Line = line;
    Top = top;
  }

  public bool Shown => Line != null;

  public string Name => Line?.Name ?? "";

  public string Text => Line?.Text ?? "";

  public int Role => Line?.Role ?? ChatLine.Viewer;

  /// <summary>A Super Chat's amount, such as "₩10,000"; empty for every other message.</summary>
  public string Amount => Line != null && Line.Role == ChatLine.Paid ? Line.Amount ?? "" : "";

  public bool Equals(ChatRow other) =>
    Key == other.Key && ReferenceEquals(Line, other.Line) && Top == other.Top;

  public override bool Equals(object obj) => obj is ChatRow other && Equals(other);

  public override int GetHashCode() => Key;
}
