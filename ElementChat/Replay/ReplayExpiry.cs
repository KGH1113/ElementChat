namespace ElementChat.Replay;

// On seek ReplayApi delivers the whole history with a single clock value. A timed
// expiry therefore needs a small marker of its own to keep expired rows hidden.
internal sealed class ReplayExpiry
{
  public int[] Ages;
}
