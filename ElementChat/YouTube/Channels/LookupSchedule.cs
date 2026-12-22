using System;
using ElementChat.Chat;

namespace ElementChat.YouTube.Channels;

// When to ask for the channel's listing again.
internal sealed class LookupSchedule
{
  private const int LiveMs = 8000,
    IdleMs = 15000,
    FastMs = 2000,
    StartupMs = 12000,
    ChangeMs = 30000,
    LongestBackoffMs = 60000;
  private long _due,
    _fastUntil,
    _lastStarted = -10000,
    _throttleUntil;
  private int _failures;

  public bool Due(long now) => now >= _due && now >= _throttleUntil;

  public void Started(long now) => _lastStarted = now;

  public bool Throttled(long now) => now < _throttleUntil;

  public int RetrySeconds(long now) => (int)((Math.Max(0, _throttleUntil - now) + 999) / 1000);

  public bool Hurrying(long now) => now < _fastUntil;

  // A stream changed or was lost.
  public void WatchChange(long now) => _fastUntil = now + ChangeMs;

  // A lone stream was just selected.
  public void WatchStartup(long now) => _fastUntil = Math.Max(_fastUntil, now + StartupMs);

  public void Succeeded(long now, bool missing, bool live)
  {
    _failures = 0;
    _due =
      now
      + (
        missing || Hurrying(now) ? FastMs
        : live ? LiveMs
        : IdleMs
      );
  }

  public void Failed(long now, ConnectionState reason)
  {
    int wait = Math.Min(LongestBackoffMs, 2500 << Math.Min(_failures++, 5));
    if (reason == ConnectionState.NotFound)
      wait = LongestBackoffMs;
    _due = now + wait;
  }

  // Ask no earlier than the service allows, keeping the planned time.
  public void Throttle(long now, int cooldown) => _throttleUntil = Math.Max(_throttleUntil, now + cooldown);

  // Ask again exactly when the service allows.
  public void Pause(long now, int cooldown)
  {
    Throttle(now, cooldown);
    _due = _throttleUntil;
  }

  // A manual check, at most once a second.
  public void Hasten(long now) => _due = Math.Max(now, _lastStarted + 1000);
}
