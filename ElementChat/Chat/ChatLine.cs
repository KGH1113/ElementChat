using System;

namespace ElementChat.Chat;

// Shared by the worker, the overlay and ReplayApi. Never put credentials or YouTube IDs here.
// Immutable after publication. Arrays are ordered oldest first and replaced, never mutated.
internal sealed class ChatLine
{
  public const int Capacity = 10;
  public const int Viewer = 0,
    Member = 1,
    Moderator = 2,
    Owner = 3,
    Paid = 4;

  public string Name = "";
  public string Text = "";
  public string Amount = "";
  public int Role;

  [NonSerialized]
  public long ArrivedMs;
}
