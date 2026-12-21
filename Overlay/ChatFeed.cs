using System;

namespace ElementChat;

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

  /// <summary>
  /// How faint the row is while the top of the element fades: 2 in the topmost
  /// row of a full element, 1 in the one under it, 0 everywhere else.
  /// </summary>
  public readonly byte Dim;

  public ChatRow(int key, ChatLine line, bool top, byte dim = 0)
  {
    Key = key;
    Line = line;
    Top = top;
    Dim = dim;
  }

  public bool Shown => Line != null;

  public string Name => Line?.Name ?? "";

  public string Text => Line?.Text ?? "";

  public int Role => Line?.Role ?? ChatLine.Viewer;

  /// <summary>A Super Chat's amount, such as "₩10,000"; empty for every other message.</summary>
  public string Amount => Line != null && Line.Role == ChatLine.Paid ? Line.Amount ?? "" : "";

  public bool Equals(ChatRow other) =>
    Key == other.Key && ReferenceEquals(Line, other.Line) && Top == other.Top && Dim == other.Dim;

  public override bool Equals(object obj) => obj is ChatRow other && Equals(other);

  public override int GetHashCode() => Key;
}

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
