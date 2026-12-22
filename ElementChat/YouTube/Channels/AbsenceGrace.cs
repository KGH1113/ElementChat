namespace ElementChat.YouTube.Channels;

// How long a selected stream may be missing from the listing before it is
// given up. Empty indexes can be cached. Only give up the working connection
// after a sustained absence; a new broadcast skips this grace period.
internal sealed class AbsenceGrace
{
  private const int GraceMs = 12000,
    ConfirmMs = 2000;
  private long _since = -1;
  private string _alternate;
  private long _alternateSince;

  public bool Active => _since >= 0;

  public void Clear()
  {
    _since = -1;
    _alternate = null;
  }

  // True while the absence is not yet proven. The replacement is the first
  // stream that could be taken instead, or null when there is none.
  public bool Tolerates(string replacement, long now)
  {
    if (_since < 0)
      _since = now;
    // Two consecutive listings with another viable room are stronger
    // evidence than an empty index. Still reject a single cached result.
    if (replacement != _alternate)
    {
      _alternate = replacement;
      _alternateSince = now;
    }
    return now - _since < GraceMs && (replacement == null || now - _alternateSince < ConfirmMs);
  }
}
