namespace ElementChat.Replay;

// The serialized types contain only visible text and relative ages, never service IDs.
internal sealed class ReplayLine
{
  public string Name,
    Text,
    Amount;
  public int Role;
  public long AgeMs;
}
