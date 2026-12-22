using System;

namespace ElementChat.Replay;

// Finds ReplayApi, keeps the provider registered and reaches the recording run.
internal sealed class ReplayConnection : IReplayRun, IDisposable
{
  private readonly ReplayWarning _warning;
  private ReplayApiBinding _api;
  private volatile bool _rescan = true;
  private bool _disposed;
  private long _nextCheck;

  public ReplayConnection(ReplayWarning warning)
  {
    _warning = warning;
    AppDomain.CurrentDomain.AssemblyLoad += AssemblyLoaded;
  }

  public bool Available { get; private set; }

  public bool IsRecording => Available && _api.Recording();

  public bool AddEvent(object value) => _api.AddEvent(value);

  // Registers on the main thread, and again if TUFReplay has dropped the provider.
  public void Tick(long liveMs, ReplayProvider provider)
  {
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
        provider.OnReplayEnd();
        Available = _api.Register(ReplayApiBinding.Id, provider);
      }
    }
    catch (Exception)
    {
      Available = false;
      _warning.Raise();
    }
  }

  private void AssemblyLoaded(object sender, AssemblyLoadEventArgs args)
  {
    if (_api == null && !args.LoadedAssembly.IsDynamic && args.LoadedAssembly.GetName().Name == "TUFReplay")
      _rescan = true;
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
      _warning.Raise();
    }
    Available = false;
  }
}
