namespace ElementChat.YouTube.Channels;

// How long a selected stream may be missing from the listing before it is
// given up. Empty indexes can be cached. Only give up the working connection
// after a sustained absence; a new broadcast skips this grace period.
internal sealed class AbsenceGrace
{
  const int GraceMs = 12000,
    ConfirmMs = 2000;
  long since = -1;
  string alternate;
  long alternateSince;

  internal bool Active => since >= 0;

  internal void Clear()
  {
    since = -1;
    alternate = null;
  }

  // True while the absence is not yet proven. The replacement is the first
  // stream that could be taken instead, or null when there is none.
  internal bool Tolerates(string replacement, long now)
  {
    if (since < 0)
      since = now;
    // Two consecutive listings with another viable room are stronger
    // evidence than an empty index. Still reject a single cached result.
    if (replacement != alternate)
    {
      alternate = replacement;
      alternateSince = now;
    }
    return now - since < GraceMs && (replacement == null || now - alternateSince < ConfirmMs);
  }
}
