using System;
using ElementChat.Chat;

namespace ElementChat.Overlay.Feed;

/// <summary>
/// Reads the chat once a frame for one element: the newest messages that fit
/// its rows and are not too old. Until something changes it costs a few
/// comparisons, makes nothing and answers the same <see cref="ChatShown"/>.
/// </summary>
/// <remarks>
/// A message keeps its key for as long as it shows, and a message that comes
/// takes the key of one that left. So a new message rewrites one row's words
/// and moves the others, rather than rewriting every row, and the element
/// never has more than <see cref="ChatLine.Capacity"/> row views. While the
/// top fades, only the rows that reach or leave the top two places change with it.
/// </remarks>
internal sealed class ChatFeed
{
  // The message each key shows now.
  private readonly ChatLine[] _held = new ChatLine[ChatLine.Capacity];

  // The messages to show, oldest first, while they are worked out.
  private readonly ChatLine[] _next = new ChatLine[ChatLine.Capacity];

  private ChatLine[] _display;
  private int _rows = -1;
  private long _hideMs = -1;
  private bool _fade;

  // The answer holds while the clock stays in [_from, _until): before, a message hidden as old was not yet; after, one shown is.
  private long _from = long.MinValue;
  private long _until = long.MaxValue;
  public long NextExpiry => _until;
  private ChatShown _shown = ChatShown.Empty();

  /// <param name="display">The chat, oldest first; its messages are only read.</param>
  /// <param name="nowMs">The clock <see cref="ChatLine.ArrivedMs"/> is on.</param>
  /// <param name="rows">How many messages show at most.</param>
  /// <param name="hideMs">How long a message shows; 0 keeps them.</param>
  /// <param name="fade">Whether the rows at the top of a full element are fainter (<see cref="ChatRow.Dim"/>).</param>
  public ChatShown Read(ChatLine[] display, long nowMs, int rows, long hideMs, bool fade = false)
  {
    display ??= Array.Empty<ChatLine>();
    rows = Math.Max(1, Math.Min(ChatLine.Capacity, rows));
    hideMs = Math.Max(0, hideMs);
    if (
      ReferenceEquals(display, _display)
      && rows == _rows
      && hideMs == _hideMs
      && fade == _fade
      && (hideMs == 0 || (nowMs >= _from && nowMs < _until))
    )
      return _shown;
    // Which rows are faint depends on how many there may be, not only on which messages show.
    bool placed = rows != _rows || fade != _fade;
    _display = display;
    _rows = rows;
    _hideMs = hideMs;
    _fade = fade;

    int count = Pick(display, nowMs, rows, hideMs);
    if (placed || !Same(count))
      _shown = Take(count);
    Array.Clear(_next, 0, _next.Length);
    return _shown;
  }

  // The newest messages that fit and are young enough, into _next oldest first; how many.
  private int Pick(ChatLine[] display, long nowMs, int rows, long hideMs)
  {
    _from = long.MinValue;
    _until = long.MaxValue;
    int count = 0;
    for (int i = display.Length - 1; i >= 0 && count < rows; i--)
    {
      ChatLine line = display[i];
      if (line == null || Array.IndexOf(_next, line, 0, count) >= 0)
        continue;
      if (hideMs > 0)
      {
        long gone = line.ArrivedMs + hideMs;
        if (nowMs >= gone)
        {
          // A clock set back, as a replay seeks, shows it again.
          _from = Math.Max(_from, gone);
          continue;
        }
        _until = Math.Min(_until, gone);
      }
      _next[count++] = line;
    }
    Array.Reverse(_next, 0, count);
    return count;
  }

  // Whether _next is what shows already.
  private bool Same(int count)
  {
    if (count != _shown.Count)
      return false;
    ChatRow[] rows = _shown.Rows;
    int first = rows.Length - count;
    for (int i = 0; i < count; i++)
      if (!ReferenceEquals(rows[first + i].Line, _next[i]))
        return false;
    return true;
  }

  // The rows for _next: a message that stays keeps its key, one that comes takes a free one.
  private ChatShown Take(int count)
  {
    for (int key = 0; key < _held.Length; key++)
      if (_held[key] != null && Array.IndexOf(_next, _held[key], 0, count) < 0)
        _held[key] = null;
    ChatRow[] rows = _shown.Rows;
    int first = rows.Length - count;
    for (int i = 0; i < count; i++)
    {
      ChatLine line = _next[i];
      int key = Array.IndexOf(_held, line);
      if (key < 0)
      {
        key = Array.IndexOf(_held, null);
        _held[key] = line;
      }
      rows[first + i] = new ChatRow(key, line, i == 0, Dim(i, count));
    }
    int empty = 0;
    for (int key = 0; key < _held.Length; key++)
      if (_held[key] == null)
        rows[empty++] = new ChatRow(key, null, false);
    return _shown.Changed(count);
  }

  // How faint the message at index (oldest first) of count is: only the top two places of an element of five
  // rows or more fade, and the top one of three or four; a shorter element has no room to lose a row to it.
  private byte Dim(int index, int count)
  {
    if (!_fade || _rows < 3)
      return 0;
    int place = _rows - count + index;
    if (_rows < 5)
      return place == 0 ? (byte)1 : (byte)0;
    return place == 0 ? (byte)2
      : place == 1 ? (byte)1
      : (byte)0;
  }
}
