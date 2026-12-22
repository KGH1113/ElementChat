using System;

namespace ElementChat.YouTube.LiveChat;

// Doubling pauses between failed reads, and a limit on how many in a row.
internal sealed class NetworkBackoff
{
  private int pause = 1000;
  private int failures;

  // False once the connection should be given up.
  internal bool TryNext(out int ms)
  {
    ms = pause;
    if (++failures >= 6)
      return false;
    pause = Math.Min(pause * 2, 30000);
    return true;
  }

  internal void Reset()
  {
    pause = 1000;
    failures = 0;
  }
}
