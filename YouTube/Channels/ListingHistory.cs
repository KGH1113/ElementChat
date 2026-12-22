using System;

namespace ElementChat.YouTube.Channels;

// A temporary omission or reshuffle must not make a known stream look new.
internal sealed class ListingHistory
{
  readonly string[][] listings = new string[8][];
  int cursor;

  internal void Remember(string[] listing)
  {
    listings[cursor] = listing;
    cursor = (cursor + 1) % listings.Length;
  }

  internal bool Contains(string id)
  {
    foreach (var recent in listings)
      if (recent != null && Array.IndexOf(recent, id) >= 0)
        return true;
    return false;
  }
}
