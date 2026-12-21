using System;
using System.Diagnostics;
using System.Threading;
using static ElementChat.Tests.Program;

namespace ElementChat.Tests;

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
    string preference = null;
    ChatSession.Start(Console.WriteLine, () => true, false, rememberChannel: value => preference = value);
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
    var previous = ChatSession.Display;
    try
    {
      Check(ChatSession.Connect(source) && ChatSession.IsChannel, "Open a live public channel");
      while (tick.ElapsedMilliseconds < seconds * 1000L)
      {
        long start = GC.GetAllocatedBytesForCurrentThread();
        ChatSession.Update();
        var lines = ChatSession.Display;
        gameBytes += GC.GetAllocatedBytesForCurrentThread() - start;
        Check(lines.Length <= ChatLine.Capacity, "Bounded display");
        if (ChatSession.Status == ConnectionState.Live)
        {
          online++;
          if (ChatSession.PushReady)
            pushed++;
          if (warmHeap == 0 && tick.ElapsedMilliseconds >= Math.Min(60000, seconds * 500))
            warmHeap = GC.GetTotalMemory(true);
        }
        if (state != ChatSession.Status)
        {
          state = ChatSession.Status;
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
        if (ChatSession.Wakeups != notifications)
        {
          notifications = ChatSession.Wakeups;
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
        first >= 0 && live > 0 && ChatSession.Status == ConnectionState.Live,
        "Channel still connected at end of observation: " + ChatSession.Status
      );
      Check(changes > 1 && notifications > 0, "Received live updates");
      Check(preference != null && preference.Contains("|UC"), "Pinned channel on public stream");
      ChatSession.Disconnect();
      Check(preference == "" && ChatSession.Display.Length == 0, "Clear auto connection");
    }
    finally
    {
      ChatSession.Stop();
    }
  }
}
