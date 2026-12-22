using System.Collections.Generic;

namespace ElementChat.YouTube.LiveChat;

// The last ids of the chat, so that overlapping pages show nothing twice.
// Bounded: the oldest id is forgotten first.
internal sealed class RecentIds
{
  public const int Limit = 4096;
  private readonly HashSet<string> _seen = new();
  private readonly Queue<string> _order = new();

  // Once full, adding an id means that another one may have been forgotten.
  public bool Full => _order.Count == Limit;

  // False for an id that is missing or already remembered.
  public bool Add(string id)
  {
    if (string.IsNullOrEmpty(id) || !_seen.Add(id))
      return false;
    if (Full)
      _seen.Remove(_order.Dequeue());
    _order.Enqueue(id);
    return true;
  }
}
