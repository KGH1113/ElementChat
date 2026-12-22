using System;

namespace ElementChat.YouTube.Channels;

// Streams that are over or resting. YouTube can briefly return an older
// listing during a restart. Keep a bounded history so a stale result cannot
// bounce the overlay back to A.
internal sealed class StreamCooldowns
{
  private const int FirstOpeningMs = 2000;

  private struct Retired
  {
    public string Id;
    public long Until;
    public int Attempts;
  }

  private readonly Retired[] _retired = new Retired[16];
  private int _cursor;

  public bool Resting(string id, long now)
  {
    for (int i = 0; i < _retired.Length; i++)
      if (_retired[i].Until > now && _retired[i].Id == id)
        return true;
    return false;
  }

  // Returns when the stream may be taken again. An empty ID is not a stream.
  public long Rest(string video, long now, int duration, bool opening)
  {
    if (video.Length == 0)
      return now;
    ref Retired room = ref _retired[Slot(video)];
    // A restart can appear in the Live tab a few seconds before its chat
    // opens. Back off per video so two unavailable rooms cannot cause a loop.
    if (opening)
    {
      if (now - room.Until >= 60000)
        room.Attempts = 0;
      duration = Math.Min(duration, FirstOpeningMs << room.Attempts);
      room.Attempts = Math.Min(4, room.Attempts + 1);
    }
    else
      room.Attempts = 0;
    room.Until = now + duration;
    return room.Until;
  }

  // The stream's own entry, or the oldest one handed over to it.
  private int Slot(string video)
  {
    int slot = 0;
    while (slot < _retired.Length && _retired[slot].Id != video)
      slot++;
    if (slot < _retired.Length)
      return slot;
    slot = _cursor;
    _cursor = (_cursor + 1) % _retired.Length;
    _retired[slot] = new Retired { Id = video };
    return slot;
  }
}
