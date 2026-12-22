using System;
using ElementChat.Chat;

namespace ElementChat.Overlay.Feed;

/// <summary>
/// A version of this element's row buffer. Only the game thread reads or
/// updates it. ElementUI copies each ChatRow into an ItemSlot, so the same
/// ten slots can be filled in place for the next update. Keep a row value,
/// not the array, to refer to an earlier message.
/// </summary>
internal readonly struct ChatShown : IEquatable<ChatShown>
{
  public readonly ChatRow[] Rows;
  public readonly int Count;
  private readonly int _revision;

  private ChatShown(ChatRow[] rows, int count, int revision)
  {
    Rows = rows;
    Count = count;
    _revision = revision;
  }

  public static ChatShown Empty()
  {
    var rows = new ChatRow[ChatLine.Capacity];
    for (int key = 0; key < rows.Length; key++)
      rows[key] = new ChatRow(key, null, false);
    return new ChatShown(rows, 0, 0);
  }

  public ChatShown Changed(int count) => new(Rows, count, unchecked(_revision + 1));

  public bool Equals(ChatShown other) => ReferenceEquals(Rows, other.Rows) && _revision == other._revision;

  public override bool Equals(object obj) => obj is ChatShown other && Equals(other);

  public override int GetHashCode() => _revision;
}
