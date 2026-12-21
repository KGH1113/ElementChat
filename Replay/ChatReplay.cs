using System;

namespace ElementChat;

// The serialized types contain only visible text and relative ages, never service IDs.
internal sealed class ReplayLine
{
  public string Name,
    Text,
    Amount;
  public int Role;
  public long AgeMs;
}

internal sealed class ReplayPage
{
  public ReplayLine[] Lines;
}

internal sealed class ReplayDelta
{
  public int[] Retained;
  public ReplayLine[] Added;
}

// On seek ReplayApi delivers the whole history with a single clock value. A timed
// expiry therefore needs a small marker of its own to keep expired rows hidden.
internal sealed class ReplayExpiry
{
  public int[] Ages;
}

internal sealed class ChatReplay : IDisposable
{
  private readonly Action<string> _log;
  private ChatLine[] _live = Array.Empty<ChatLine>();
  private ChatLine[] _excluded = Array.Empty<ChatLine>();
  private ChatLine[] _recordable = Array.Empty<ChatLine>();
  private ReplayApiBinding _api;
  private volatile bool _rescan = true;
  private bool _disposed,
    _record = true,
    _warned;
  private long _nextCheck,
    _liveNow;
  private long _lastExpiry = long.MinValue;

  // ReplayApi v2 serializes AddEvent synchronously on the game thread. These
  // buffers belong only to the writer. Neither snapshots nor playback share them.
  private readonly ReplayDelta _change = new() { Retained = Array.Empty<int>(), Added = Array.Empty<ReplayLine>() };
  private readonly ReplayExpiry _expiry = new() { Ages = Array.Empty<int>() };

  public ChatReplay(Action<string> log)
  {
    _log = log;
    AppDomain.CurrentDomain.AssemblyLoad += AssemblyLoaded;
  }

  public bool Record
  {
    get => _record;
    set
    {
      if (_record == value)
        return;
      _record = value;
      // End a recorded conversation with a clear event. Messages seen while
      // disabled must not leak via retained indices or the next run's snapshot.
      _excluded = value ? _live : Array.Empty<ChatLine>();
      if (!value && _recordable.Length != 0)
        SaveChange(_recordable, Array.Empty<ChatLine>());
      _recordable = Array.Empty<ChatLine>();
    }
  }

  public bool Available { get; private set; }
  public bool Playing { get; private set; }
  public ChatLine[] Display { get; private set; } = Array.Empty<ChatLine>();
  public long NowMs { get; private set; }
  public bool LimitReached { get; private set; }

  public void Tick(long liveMs)
  {
    _liveNow = liveMs;
    if (_disposed || (liveMs < _nextCheck && !_rescan))
      return;
    _nextCheck = liveMs + 2000;
    try
    {
      if (_rescan)
      {
        _rescan = false;
        _api ??= ReplayApiBinding.Resolve();
      }
      if (_api == null)
        return;
      if (!Available || !_api.Registered(ReplayApiBinding.Id))
      {
        OnReplayEnd();
        Available = _api.Register(ReplayApiBinding.Id, this);
      }
    }
    catch (Exception)
    {
      Available = false;
      WarnOnce();
    }
  }

  public void Publish(ChatLine[] lines, long liveMs)
  {
    _liveNow = liveMs;
    _live = lines ?? Array.Empty<ChatLine>();
    if (!_record)
      return;

    var previous = _recordable;
    int skip = 0;
    // Unchanged rows always precede new ones in a page, including after moderation.
    while (skip < _live.Length && Array.IndexOf(_excluded, _live[skip]) >= 0)
      skip++;
    if (skip == 0)
    {
      _excluded = Array.Empty<ChatLine>();
      _recordable = _live;
    }
    else
    {
      _recordable = new ChatLine[_live.Length - skip];
      Array.Copy(_live, skip, _recordable, 0, _recordable.Length);
    }
    if (previous.Length != 0 || _recordable.Length != 0)
      SaveChange(previous, _recordable);
  }

  // Called only when a visible row times out. Multiple copies of the same overlay
  // share one marker. The default, untimed mode never writes these events.
  public void Expire()
  {
    if (!_record || _recordable.Length == 0 || _lastExpiry == _liveNow || !CanSave())
      return;
    _lastExpiry = _liveNow;
    if (_expiry.Ages.Length != _recordable.Length)
      _expiry.Ages = new int[_recordable.Length];
    var ages = _expiry.Ages;
    for (int i = 0; i < ages.Length; i++)
      ages[i] = (int)Math.Max(0, Math.Min(86400000, _liveNow - _recordable[i].ArrivedMs));
    AddEvent(_expiry);
  }

  private void SaveChange(ChatLine[] previous, ChatLine[] next)
  {
    if (!CanSave())
      return;
    Span<int> kept = stackalloc int[ChatLine.Capacity];
    int count = 0;
    // A moderation event can remove arbitrary rows. Survivors retain their
    // order, followed by the new rows, so a single walk is sufficient.
    for (int i = 0; i < previous.Length && count < next.Length; i++)
      if (ReferenceEquals(previous[i], next[count]))
        kept[count++] = i;
    if (count == next.Length && count == previous.Length)
      return;
    if (_change.Retained.Length != count)
      _change.Retained = new int[count];
    kept.Slice(0, count).CopyTo(_change.Retained);
    if (_change.Added.Length != next.Length - count)
      _change.Added = new ReplayLine[next.Length - count];
    Save(next, count, _change.Added);
    AddEvent(_change);
    // Do not keep names or messages alive once the chat window has moved on.
    foreach (ReplayLine line in _change.Added)
      line.Name = line.Text = line.Amount = null;
  }

  private bool CanSave()
  {
    try
    {
      return Available && !Playing && !LimitReached && _api.Recording();
    }
    catch (Exception)
    {
      LimitReached = true;
      WarnOnce();
      return false;
    }
  }

  private void AddEvent(object value)
  {
    try
    {
      if (!_api.AddEvent(value))
        LimitReached = true;
    }
    catch (Exception)
    {
      // Do not chain another delta onto an event that was never saved.
      LimitReached = true;
      WarnOnce();
    }
  }

  private void Save(ChatLine[] lines, int start, ReplayLine[] result)
  {
    for (int i = start; i < lines.Length; i++)
    {
      var line = lines[i];
      ReplayLine saved = result[i - start] ??= new ReplayLine();
      saved.Name = line.Name;
      saved.Text = line.Text;
      saved.Amount = line.Amount;
      saved.Role = line.Role;
      saved.AgeMs = Math.Max(0, _liveNow - line.ArrivedMs);
    }
  }

  // These public method names and signatures are the ReplayApi v2 provider contract.
  public ReplayPage CaptureRunState()
  {
    LimitReached = false;
    _lastExpiry = long.MinValue;
    if (!_record || _recordable.Length == 0)
      return null;
    var page = new ReplayPage { Lines = new ReplayLine[_recordable.Length] };
    Save(_recordable, 0, page.Lines);
    return page;
  }

  public void OnReplayBegin(bool render)
  {
    Playing = true;
    Display = Array.Empty<ChatLine>();
    NowMs = 0;
  }

  public void OnReplayEnd()
  {
    Playing = false;
    Display = Array.Empty<ChatLine>();
    NowMs = 0;
  }

  public void OnReplayClock(long ticks) => NowMs = Math.Max(0, ticks / TimeSpan.TicksPerMillisecond);

  public void OnReplayState(ReplayPage page, long ticks)
  {
    OnReplayClock(ticks);
    Display = Restore(null, page?.Lines, NowMs);
  }

  public void OnReplayEvent(ReplayDelta delta, long ticks)
  {
    if (delta != null)
      Display = Restore(delta.Retained, delta.Added, Math.Max(0, ticks / TimeSpan.TicksPerMillisecond));
  }

  public void OnReplayEvent(ReplayExpiry expiry, long ticks)
  {
    if (expiry?.Ages == null || expiry.Ages.Length != Display.Length)
      return;
    long now = Math.Max(0, ticks / TimeSpan.TicksPerMillisecond);
    ChatLine[] adjusted = null;
    for (int i = 0; i < Display.Length; i++)
    {
      var line = Display[i];
      long arrival = now - Math.Max(0, Math.Min(86400000, expiry.Ages[i]));
      if (line.ArrivedMs <= arrival)
        continue;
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

  private ChatLine[] Restore(int[] retained, ReplayLine[] added, long now)
  {
    int kept = Math.Min(ChatLine.Capacity, retained?.Length ?? 0);
    int count = Math.Min(ChatLine.Capacity - kept, added?.Length ?? 0);
    if (kept + count == 0)
      return Array.Empty<ChatLine>();
    var result = new ChatLine[kept + count];
    int n = 0,
      last = -1;
    for (int i = 0; i < kept; i++)
    {
      int index = retained[i];
      if (index > last && index < Display.Length)
      {
        result[n++] = Display[index];
        last = index;
      }
    }
    for (int i = 0; i < count; i++)
    {
      var line = added[i];
      if (line == null)
        continue;
      result[n++] = new ChatLine
      {
        Name = ChatText.Clean(line.Name, 40),
        Text = ChatText.Clean(line.Text, 240),
        Amount = ChatText.Clean(line.Amount, 24),
        Role = Math.Max(0, Math.Min(ChatLine.Paid, line.Role)),
        ArrivedMs = now - Math.Max(0, Math.Min(line.AgeMs, 86400000)),
      };
    }
    if (n != result.Length)
      Array.Resize(ref result, n);
    return result;
  }

  private void AssemblyLoaded(object sender, AssemblyLoadEventArgs args)
  {
    if (_api == null && !args.LoadedAssembly.IsDynamic && args.LoadedAssembly.GetName().Name == "TUFReplay")
      _rescan = true;
  }

  private void WarnOnce()
  {
    if (!_warned)
      _log?.Invoke("TUFReplay chat recording unavailable. Check ReplayApi v2 and the TUFReplay log.");
    _warned = true;
  }

  public void Dispose()
  {
    if (_disposed)
      return;
    _disposed = true;
    AppDomain.CurrentDomain.AssemblyLoad -= AssemblyLoaded;
    try
    {
      if (Available)
        _api.Unregister(ReplayApiBinding.Id);
    }
    catch (Exception)
    {
      WarnOnce();
    }
    Available = false;
    OnReplayEnd();
  }
}
