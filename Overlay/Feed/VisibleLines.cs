using System;
using ElementChat.Chat;
using UnityEngine;

namespace ElementChat.Overlay.Feed;

/// <summary>
/// Which messages of the chat an element shows: the newest that fit its rows
/// and are not too old, and for how long that stays the answer.
/// </summary>
internal sealed class VisibleLines
{
  // The messages to show, oldest first, while they are worked out and placed.
  private readonly ChatLine[] _lines = new ChatLine[ChatLine.Capacity];

  private ChatLine[] _display;
  private int _rows = -1;
  private long _hideMs = -1;

  // The answer holds while the clock stays in [_from, _until): before, a message hidden as old was not yet; after, one shown is.
  private long _from = long.MinValue;
  private long _until = long.MaxValue;

  /// <summary>When the first of the picked messages grows too old; <see cref="long.MaxValue"/> for never.</summary>
  public long NextExpiry => _until;

  /// <summary>The messages of the last <see cref="Pick"/>, oldest first, until <see cref="Forget"/>.</summary>
  public ChatLine[] Lines => _lines;

  /// <summary>How long a message shows in milliseconds; 0 keeps them.</summary>
  public static long HideMs(bool hide, float seconds) =>
    hide && seconds > 0 ? (long)(Mathf.Min(seconds, 86400) * 1000) : 0;

  /// <summary>Whether the last pick still answers this.</summary>
  public bool Holds(ChatLine[] display, long nowMs, int rows, long hideMs) =>
    ReferenceEquals(display, _display)
    && rows == _rows
    && hideMs == _hideMs
    && (hideMs == 0 || (nowMs >= _from && nowMs < _until));

  /// <summary>Picks into <see cref="Lines"/>; how many.</summary>
  public int Pick(ChatLine[] display, long nowMs, int rows, long hideMs)
  {
    _display = display;
    _rows = rows;
    _hideMs = hideMs;
    _from = long.MinValue;
    _until = long.MaxValue;
    int count = 0;
    for (int i = display.Length - 1; i >= 0 && count < rows; i--)
    {
      ChatLine line = display[i];
      if (line == null || Array.IndexOf(_lines, line, 0, count) >= 0)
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
      _lines[count++] = line;
    }
    Array.Reverse(_lines, 0, count);
    return count;
  }

  /// <summary>Lets go of the picked messages once they are placed.</summary>
  public void Forget() => Array.Clear(_lines, 0, _lines.Length);
}
