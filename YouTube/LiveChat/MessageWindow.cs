using System;
using System.Collections.Generic;
using ElementChat.Chat;

namespace ElementChat.YouTube.LiveChat;

// The messages a viewer sees: the newest few, after removals and bans.
internal sealed class MessageWindow
{
  private readonly List<(string Id, string Author, ChatLine Line)> rows = new(ChatLine.Capacity + 1);
  private readonly RecentIds recent = new();
  private ChatLine[] last = Array.Empty<ChatLine>();
  private bool changed;

  internal void Apply(YouTubeItem item)
  {
    if (!string.IsNullOrEmpty(item.DeletedId) || !string.IsNullOrEmpty(item.BannedAuthorId))
      Retract(item.DeletedId, item.BannedAuthorId);
    if (item.Line == null || !Remember(item.Id))
      return;
    rows.Add((item.Id, item.AuthorId, item.Line));
    if (rows.Count > ChatLine.Capacity)
      rows.RemoveAt(0);
    changed = true;
  }

  // The visible lines as a new array, or null when they are what they were
  // the last time. A published array is never written again.
  internal ChatLine[] TakeSnapshot()
  {
    if (!changed)
      return null;
    changed = false;
    // A page can add and then retract the same row. Compare the
    // final window before allocating anything for the game thread.
    if (IsLast())
      return null;
    var snapshot = rows.Count == 0 ? Array.Empty<ChatLine>() : new ChatLine[rows.Count];
    for (int i = 0; i < rows.Count; i++)
      snapshot[i] = rows[i].Line;
    return last = snapshot;
  }

  private bool IsLast()
  {
    if (rows.Count != last.Length)
      return false;
    for (int i = 0; i < rows.Count; i++)
      if (!ReferenceEquals(rows[i].Line, last[i]))
        return false;
    return true;
  }

  private void Retract(string deletedId, string bannedAuthorId)
  {
    // A repaired cursor can serve older history after a deletion.
    Remember(deletedId);
    for (int i = rows.Count - 1; i >= 0; i--)
    {
      if (
        (!string.IsNullOrEmpty(deletedId) && rows[i].Id == deletedId)
        || (!string.IsNullOrEmpty(bannedAuthorId) && rows[i].Author == bannedAuthorId)
      )
      {
        rows.RemoveAt(i);
        changed = true;
      }
    }
  }

  // True for an id that has not been shown.
  private bool Remember(string id)
  {
    if (!recent.Add(id))
      return false;
    // A run of deletions can age a still-visible ID out of the history.
    // Check at most ten rows when a repaired cursor serves it again.
    if (recent.Full)
      for (int i = 0; i < rows.Count; i++)
        if (rows[i].Id == id)
          return false;
    return true;
  }
}
