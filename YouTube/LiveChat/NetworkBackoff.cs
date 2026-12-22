using System;

namespace ElementChat.YouTube.LiveChat;

// Doubling pauses between failed reads, and a limit on how many in a row.
internal sealed class NetworkBackoff
{
  private int _pause = 1000;
  private int _failures;

  // False once the connection should be given up.
  public bool TryNext(out int ms)
  {
    ms = _pause;
    if (++_failures >= 6)
      return false;
    _pause = Math.Min(_pause * 2, 30000);
    return true;
  }

  public void Reset()
  {
    _pause = 1000;
    _failures = 0;
  }
}
