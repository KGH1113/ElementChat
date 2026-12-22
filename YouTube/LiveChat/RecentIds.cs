using System.Collections.Generic;

namespace ElementChat.YouTube.LiveChat;

// The last ids of the chat, so that overlapping pages show nothing twice.
// Bounded: the oldest id is forgotten first.
internal sealed class RecentIds
{
  internal const int Limit = 4096;
  private readonly HashSet<string> seen = new();
  private readonly Queue<string> order = new();

  // Once full, adding an id means that another one may have been forgotten.
  internal bool Full => order.Count == Limit;

  // False for an id that is missing or already remembered.
  internal bool Add(string id)
  {
    if (string.IsNullOrEmpty(id) || !seen.Add(id))
      return false;
    if (Full)
      seen.Remove(order.Dequeue());
    order.Enqueue(id);
    return true;
  }
}
