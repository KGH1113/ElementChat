using System;
using System.Collections.Generic;
using ElementChat.Chat;

namespace ElementChat.YouTube.LiveChat;

// The messages a viewer sees: the newest few, after removals and bans.
internal sealed class MessageWindow
{
  private readonly List<(string Id, string Author, ChatLine Line)> _rows = new(ChatLine.Capacity + 1);
  private readonly RecentIds _recent = new();
  private ChatLine[] _last = Array.Empty<ChatLine>();
  private bool _changed;

  public void Apply(YouTubeItem item)
  {
    if (!string.IsNullOrEmpty(item.DeletedId) || !string.IsNullOrEmpty(item.BannedAuthorId))
      Retract(item.DeletedId, item.BannedAuthorId);
    if (item.Line == null || !Remember(item.Id))
      return;
    _rows.Add((item.Id, item.AuthorId, item.Line));
    if (_rows.Count > ChatLine.Capacity)
      _rows.RemoveAt(0);
    _changed = true;
  }

  // The visible lines as a new array, or null when they are what they were
  // the last time. A published array is never written again.
  public ChatLine[] TakeSnapshot()
  {
    if (!_changed)
      return null;
    _changed = false;
    // A page can add and then retract the same row. Compare the
    // final window before allocating anything for the game thread.
    if (IsLast())
      return null;
    var snapshot = _rows.Count == 0 ? Array.Empty<ChatLine>() : new ChatLine[_rows.Count];
    for (int i = 0; i < _rows.Count; i++)
      snapshot[i] = _rows[i].Line;
    return _last = snapshot;
  }

  private bool IsLast()
  {
    if (_rows.Count != _last.Length)
      return false;
    for (int i = 0; i < _rows.Count; i++)
      if (!ReferenceEquals(_rows[i].Line, _last[i]))
        return false;
    return true;
  }

  private void Retract(string deletedId, string bannedAuthorId)
  {
    // A repaired cursor can serve older history after a deletion.
    Remember(deletedId);
    for (int i = _rows.Count - 1; i >= 0; i--)
    {
      if (
        (!string.IsNullOrEmpty(deletedId) && _rows[i].Id == deletedId)
        || (!string.IsNullOrEmpty(bannedAuthorId) && _rows[i].Author == bannedAuthorId)
      )
      {
        _rows.RemoveAt(i);
        _changed = true;
      }
    }
  }

  // True for an id that has not been shown.
  private bool Remember(string id)
  {
    if (!_recent.Add(id))
      return false;
    // A run of deletions can age a still-visible ID out of the history.
    // Check at most ten rows when a repaired cursor serves it again.
    if (_recent.Full)
      for (int i = 0; i < _rows.Count; i++)
        if (_rows[i].Id == id)
          return false;
    return true;
  }
}
