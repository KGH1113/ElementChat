using System;
using ElementChat.Chat;

namespace ElementChat.Replay;

// The chat as it was at the replay's time, rebuilt from a run's start page and events.
// A seek starts over: TUFReplay shows the page again and then applies every event up to
// the new time.
internal sealed class ReplayPlayer
{
  public bool Playing { get; private set; }
  public ChatLine[] Display { get; private set; } = Array.Empty<ChatLine>();
  public long NowMs { get; private set; }

  public void Begin()
  {
    Reset();
    Playing = true;
  }

  public void End()
  {
    Playing = false;
    Reset();
  }

  public void Clock(long nowMs) => NowMs = nowMs;

  public void Show(ReplayPage page, long nowMs)
  {
    Clock(nowMs);
    Display = Restore(null, page?.Lines, nowMs);
  }

  public void Apply(ReplayDelta delta, long nowMs)
  {
    if (delta != null)
      Display = Restore(delta.Retained, delta.Added, nowMs);
  }

  // Moves rows back to the age they had when one of them expired while recording.
  public void Apply(ReplayExpiry expiry, long nowMs)
  {
    if (expiry?.Ages == null || expiry.Ages.Length != Display.Length)
      return;
    ChatLine[] adjusted = null;
    for (int i = 0; i < Display.Length; i++)
    {
      var line = Display[i];
      long arrival = ArrivalMs(expiry.Ages[i], nowMs);
      if (line.ArrivedMs <= arrival)
        continue;
      // Published lines and arrays are immutable: replace them, never change them.
      adjusted ??= (ChatLine[])Display.Clone();
      adjusted[i] = new ChatLine
      {
        Name = line.Name,
        Text = line.Text,
        Role = line.Role,
        Amount = line.Amount,
        ArrivedMs = arrival,
      };
    }
    if (adjusted != null)
      Display = adjusted;
  }

  private void Reset()
  {
    Display = Array.Empty<ChatLine>();
    NowMs = 0;
  }

  // Saved runs are untrusted input, so sizes, indices and every field are bounded.
  private ChatLine[] Restore(int[] retained, ReplayLine[] added, long nowMs)
  {
    int kept = Math.Min(ChatLine.Capacity, retained?.Length ?? 0);
    int count = Math.Min(ChatLine.Capacity - kept, added?.Length ?? 0);
    if (kept + count == 0)
      return Array.Empty<ChatLine>();
    var result = new ChatLine[kept + count];
    int filled = Retain(retained, kept, result);
    for (int i = 0; i < count; i++)
      if (added[i] != null)
        result[filled++] = Line(added[i], nowMs);
    if (filled != result.Length)
      Array.Resize(ref result, filled);
    return result;
  }

  // Copies the rows of the current page which survive, and returns how many did.
  private int Retain(int[] retained, int kept, ChatLine[] result)
  {
    int filled = 0,
      last = -1;
    for (int i = 0; i < kept; i++)
    {
      int index = retained[i];
      if (index > last && index < Display.Length)
      {
        result[filled++] = Display[index];
        last = index;
      }
    }
    return filled;
  }

  private static ChatLine Line(ReplayLine saved, long nowMs) =>
    new()
    {
      Name = ChatText.Clean(saved.Name, 40),
      Text = ChatText.Clean(saved.Text, 240),
      Amount = ChatText.Clean(saved.Amount, 24),
      Role = Math.Max(0, Math.Min(ChatLine.Paid, saved.Role)),
      ArrivedMs = ArrivalMs(saved.AgeMs, nowMs),
    };

  private static long ArrivalMs(long ageMs, long nowMs) => nowMs - Math.Max(0, Math.Min(ageMs, ReplayEncoder.MaxAgeMs));
}
