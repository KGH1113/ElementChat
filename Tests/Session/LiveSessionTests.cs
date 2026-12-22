using System;
using System.Diagnostics;
using System.Threading;
using ElementChat.Chat;
using ElementChat.Tests.Support;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Session;

// Opt in with a public channel. Keep only aggregate counts. No viewer text,
// broadcast IDs, handles or server responses should end up in a test log.
internal static class LiveSessionTests
{
  public static void Run()
  {
    string source = Environment.GetEnvironmentVariable("ELEMENT_CHAT_SOAK_CHANNEL");
    if (string.IsNullOrEmpty(source))
      return;
    int seconds = int.TryParse(Environment.GetEnvironmentVariable("ELEMENT_CHAT_SOAK_SECONDS"), out var n)
      ? Math.Clamp(n, 30, 3600)
      : 90;
    var preferences = new MemoryPreferences { SaveChatInReplays = false };
    var session = TestSessions.Create(() => true, preferences);
    var tick = Stopwatch.StartNew();
    int live = 0,
      reads = 0,
      changes = 0,
      notifications = 0,
      retries = 0;
    long first = -1,
      gameBytes = 0,
      lastWake = 0,
      longest = 0;
    int online = 0,
      pushed = 0;
    long warmHeap = 0;
    using var process = Process.GetCurrentProcess();
    var cpuStart = process.TotalProcessorTime;
    long allocated = GC.GetTotalAllocatedBytes(true);
    var state = ConnectionState.Idle;
    var previous = session.Display;
    try
    {
      Check(session.Connect(source) && session.IsChannel, "Open a live public channel");
      while (tick.ElapsedMilliseconds < seconds * 1000L)
      {
        long start = GC.GetAllocatedBytesForCurrentThread();
        session.Tick();
        var lines = session.Display;
        gameBytes += GC.GetAllocatedBytesForCurrentThread() - start;
        Check(lines.Length <= ChatLine.Capacity, "Bounded display");
        if (session.Status == ConnectionState.Live)
        {
          online++;
          if (session.PushReady)
            pushed++;
          if (warmHeap == 0 && tick.ElapsedMilliseconds >= Math.Min(60000, seconds * 500))
            warmHeap = GC.GetTotalMemory(true);
        }
        if (state != session.Status)
        {
          state = session.Status;
          if (state == ConnectionState.Live)
            live++;
          if (state == ConnectionState.Retrying)
            retries++;
        }
        if (lines != previous)
        {
          previous = lines;
          changes++;
          if (first < 0 && lines.Length != 0)
            first = tick.ElapsedMilliseconds;
        }
        if (session.Wakeups != notifications)
        {
          notifications = session.Wakeups;
          longest = Math.Max(longest, tick.ElapsedMilliseconds - lastWake);
          lastWake = tick.ElapsedMilliseconds;
        }
        reads++;
        Thread.Sleep(16);
      }
      long total = GC.GetTotalAllocatedBytes(true) - allocated;
      Console.WriteLine(
        $"Live monitor: {seconds}s, first display {first}ms, {live} live transitions, {changes} windows, {notifications} wakes on current chat, max wake interval {longest}ms, {retries} retries"
      );
      Console.WriteLine(
        $"Live monitor: {reads} updates ({gameBytes} B on game thread incl startup), process allocated {total / 1024d / seconds:F1} KiB/s"
      );
      var cpu = process.TotalProcessorTime - cpuStart;
      long finalHeap = GC.GetTotalMemory(true);
      Console.WriteLine(
        $"Live monitor: {online}/{reads} connected frames, {pushed}/{online} with push ready, warmed and final managed heap {warmHeap / 1024d:F0}/{finalHeap / 1024d:F0} KiB, test process {cpu.TotalMilliseconds / seconds:F2} CPU ms/s"
      );
      Check(
        first >= 0 && live > 0 && session.Status == ConnectionState.Live,
        "Channel still connected at end of observation: " + session.Status
      );
      Check(changes > 1 && notifications > 0, "Received live updates");
      Check(preferences.Channel.Contains("|UC"), "Pinned channel on public stream");
      session.Disconnect();
      Check(preferences.Channel == "" && session.Display.Length == 0, "Clear auto connection");
    }
    finally
    {
      session.Dispose();
    }
  }
}
