using System;
using ElementChat.Chat;

namespace ElementChat.Overlay.Feed;

/// <summary>
/// Where the picked messages stand: which of the element's row views each one
/// keeps.
/// </summary>
/// <remarks>
/// A message keeps its key for as long as it shows, and a message that comes
/// takes the key of one that left. So a new message rewrites one row's words
/// and moves the others, rather than rewriting every row, and the element
/// never has more than <see cref="ChatLine.Capacity"/> row views.
/// </remarks>
internal sealed class ChatSlots
{
  // The message each key shows now.
  private readonly ChatLine[] _held = new ChatLine[ChatLine.Capacity];

  private ChatShown _shown = ChatShown.Empty();

  public ChatShown Shown => _shown;

  /// <summary>Puts <paramref name="count"/> messages, oldest first, on rows.</summary>
  public ChatShown Place(ChatLine[] lines, int count)
  {
    if (!Same(lines, count))
      _shown = Take(lines, count);
    return _shown;
  }

  // Whether these messages are what shows already.
  private bool Same(ChatLine[] lines, int count)
  {
    if (count != _shown.Count)
      return false;
    ChatRow[] rows = _shown.Rows;
    int first = rows.Length - count;
    for (int i = 0; i < count; i++)
      if (!ReferenceEquals(rows[first + i].Line, lines[i]))
        return false;
    return true;
  }

  // Writes the rows: empty ones first, then the messages, so the newest is last.
  private ChatShown Take(ChatLine[] lines, int count)
  {
    Release(lines, count);
    ChatRow[] rows = _shown.Rows;
    int first = rows.Length - count;
    for (int i = 0; i < count; i++)
      rows[first + i] = new ChatRow(KeyOf(lines[i]), lines[i], i == 0);
    int empty = 0;
    for (int key = 0; key < _held.Length; key++)
      if (_held[key] == null)
        rows[empty++] = new ChatRow(key, null, false);
    return _shown.Changed(count);
  }

  // Frees the keys of the messages that left.
  private void Release(ChatLine[] lines, int count)
  {
    for (int key = 0; key < _held.Length; key++)
      if (_held[key] != null && Array.IndexOf(lines, _held[key], 0, count) < 0)
        _held[key] = null;
  }

  // The key a message keeps, or a free one for a message that comes.
  private int KeyOf(ChatLine line)
  {
    int key = Array.IndexOf(_held, line);
    if (key >= 0)
      return key;
    key = Array.IndexOf(_held, null);
    _held[key] = line;
    return key;
  }
}
