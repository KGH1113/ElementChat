using System;

namespace ElementChat.Session;

// Whether the chat should stop because nothing shows it any more, and whether it is waiting to
// resume. Game thread.
internal sealed class PlacementPause
{
  private const long GraceMs = 5000;
  private readonly Func<bool> _hasPlacedOverlay;
  private long _lastViewMs;
  private bool _resume;

  // Without a way to ask about placements, a chat is never abandoned.
  public PlacementPause(Func<bool> hasPlacedOverlay) => _hasPlacedOverlay = hasPlacedOverlay;

  public void Viewed(long nowMs) => _lastViewMs = nowMs;

  public void ResumeWhenPossible(bool wanted) => _resume = wanted;

  // A replay shows its own chat, so resuming waits for it to end.
  public bool ShouldResume(bool replaying) => _resume && !replaying;

  // Grace period covers rebuilding a view or moving between the two editors.
  // Cancelling a new element must not leave an invisible polling session.
  public bool Abandoned(long nowMs)
  {
    if (_hasPlacedOverlay == null || nowMs - _lastViewMs <= GraceMs)
      return false;
    _lastViewMs = nowMs;
    return !_hasPlacedOverlay();
  }
}
