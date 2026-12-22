using System;

namespace ElementChat.YouTube.Channels;

// A temporary omission or reshuffle must not make a known stream look new.
internal sealed class ListingHistory
{
  private readonly string[][] _listings = new string[8][];
  private int _cursor;

  public void Remember(string[] listing)
  {
    _listings[_cursor] = listing;
    _cursor = (_cursor + 1) % _listings.Length;
  }

  public bool Contains(string id)
  {
    foreach (var recent in _listings)
      if (recent != null && Array.IndexOf(recent, id) >= 0)
        return true;
    return false;
  }
}
