using System;
using ElementChat.Chat;

namespace ElementChat.Overlay.Feed;

/// <summary>
/// Reads the chat once a frame for one element: <see cref="VisibleLines"/> picks
/// the messages and <see cref="ChatSlots"/> puts them on rows. Until something
/// changes it costs a few comparisons, makes nothing and answers the same
/// <see cref="ChatShown"/>.
/// </summary>
internal sealed class ChatFeed
{
  private readonly VisibleLines _window = new();
  private readonly ChatSlots _slots = new();

  public long NextExpiry => _window.NextExpiry;

  /// <param name="display">The chat, oldest first; its messages are only read.</param>
  /// <param name="nowMs">The clock <see cref="ChatLine.ArrivedMs"/> is on.</param>
  /// <param name="rows">How many messages may fit the element's height at most.</param>
  /// <param name="hideMs">How long a message shows; 0 keeps them.</param>
  public ChatShown Read(ChatLine[] display, long nowMs, int rows, long hideMs)
  {
    display ??= Array.Empty<ChatLine>();
    rows = Math.Max(1, Math.Min(ChatLine.Capacity, rows));
    hideMs = Math.Max(0, hideMs);
    if (_window.Holds(display, nowMs, rows, hideMs))
      return _slots.Shown;
    int count = _window.Pick(display, nowMs, rows, hideMs);
    ChatShown shown = _slots.Place(_window.Lines, count);
    _window.Forget();
    return shown;
  }
}
