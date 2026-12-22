using System;

namespace ElementChat.Replay;

// The object registered with TUFReplay, which finds these public method names and
// signatures by reflection: they are the ReplayApi v2 provider contract.
internal sealed class ReplayProvider
{
  private readonly ReplayRecorder _recorder;
  private readonly ReplayPlayer _player;

  public ReplayProvider(ReplayRecorder recorder, ReplayPlayer player)
  {
    _recorder = recorder;
    _player = player;
  }

  public ReplayPage CaptureRunState() => _recorder.StartRun();

  public void OnReplayBegin(bool render) => _player.Begin();

  public void OnReplayEnd() => _player.End();

  public void OnReplayClock(long ticks) => _player.Clock(Milliseconds(ticks));

  public void OnReplayState(ReplayPage page, long ticks) => _player.Show(page, Milliseconds(ticks));

  public void OnReplayEvent(ReplayDelta delta, long ticks) => _player.Apply(delta, Milliseconds(ticks));

  public void OnReplayEvent(ReplayExpiry expiry, long ticks) => _player.Apply(expiry, Milliseconds(ticks));

  private static long Milliseconds(long ticks) => Math.Max(0, ticks / TimeSpan.TicksPerMillisecond);
}
