using System;

namespace ElementChat.Replay;

// One line in the log for the whole session, however often ReplayApi fails.
internal sealed class ReplayWarning
{
  private readonly Action<string> _log;
  private bool _raised;

  public ReplayWarning(Action<string> log) => _log = log;

  public void Raise()
  {
    if (!_raised)
      _log?.Invoke("TUFReplay chat recording unavailable. Check ReplayApi v2 and the TUFReplay log.");
    _raised = true;
  }
}
