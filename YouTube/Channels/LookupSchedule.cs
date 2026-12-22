using System;
using ElementChat.Chat;

namespace ElementChat.YouTube.Channels;

// When to ask for the channel's listing again.
internal sealed class LookupSchedule
{
  const int LiveMs = 8000,
    IdleMs = 15000,
    FastMs = 2000,
    StartupMs = 12000,
    ChangeMs = 30000,
    LongestBackoffMs = 60000;
  long due,
    fastUntil,
    lastStarted = -10000,
    throttleUntil;
  int failures;

  internal bool Due(long now) => now >= due && now >= throttleUntil;

  internal void Started(long now) => lastStarted = now;

  internal bool Throttled(long now) => now < throttleUntil;

  internal int RetrySeconds(long now) => (int)((Math.Max(0, throttleUntil - now) + 999) / 1000);

  internal bool Hurrying(long now) => now < fastUntil;

  // A stream changed or was lost.
  internal void WatchChange(long now) => fastUntil = now + ChangeMs;

  // A lone stream was just selected.
  internal void WatchStartup(long now) => fastUntil = Math.Max(fastUntil, now + StartupMs);

  internal void Succeeded(long now, bool missing, bool live)
  {
    failures = 0;
    due =
      now
      + (
        missing || Hurrying(now) ? FastMs
        : live ? LiveMs
        : IdleMs
      );
  }

  internal void Failed(long now, ConnectionState reason)
  {
    int wait = Math.Min(LongestBackoffMs, 2500 << Math.Min(failures++, 5));
    if (reason == ConnectionState.NotFound)
      wait = LongestBackoffMs;
    due = now + wait;
  }

  // Ask no earlier than the service allows, keeping the planned time.
  internal void Throttle(long now, int cooldown) => throttleUntil = Math.Max(throttleUntil, now + cooldown);

  // Ask again exactly when the service allows.
  internal void Pause(long now, int cooldown)
  {
    Throttle(now, cooldown);
    due = throttleUntil;
  }

  // A manual check, at most once a second.
  internal void Hasten(long now) => due = Math.Max(now, lastStarted + 1000);
}
