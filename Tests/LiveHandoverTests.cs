using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using static ElementChat.Tests.Program;

namespace ElementChat.Tests;

// Real, independent chats from one public channel. Only the time and order
// in which the directory lists them are scripted. Never log the chat or IDs.
internal static class LiveHandoverTests
{
  sealed class LiveTab : IChannelDirectory
  {
    public string ChannelId { get; set; }
    public volatile string[] Listed;
    public readonly long[] FirstSeen = new long[4];

    public Task<string[]> LiveAsync(CancellationToken cancel)
    {
      var current = Listed;
      Interlocked.CompareExchange(ref FirstSeen[current.Length], Stopwatch.GetTimestamp(), 0);
      return Task.FromResult(current);
    }

    public void Dispose() { }
  }

  internal static void Run()
  {
    var source = Environment.GetEnvironmentVariable("ELEMENT_CHAT_HANDOVER_CHANNEL");
    if (string.IsNullOrEmpty(source))
      return;
    using var directory = new ChannelDirectory(source);
    var streams = directory.LiveAsync(default).GetAwaiter().GetResult().Distinct().Take(3).ToArray();
    Check(streams.Length == 3, "Select a public channel with at least three live chats");
    var tab = new LiveTab { ChannelId = directory.ChannelId, Listed = new[] { streams[0] } };
    string preference = null;
    string resolved = null;
    void Start() =>
      ChatSession.Start(
        Console.WriteLine,
        () => true,
        false,
        savedChannel: preference,
        rememberChannel: value => preference = value,
        directory: path =>
        {
          resolved = path;
          return tab;
        }
      );

    long AwaitRoom(int index, bool uninterrupted = false)
    {
      var timer = Stopwatch.StartNew();
      while (timer.ElapsedMilliseconds < 20000)
      {
        ChatSession.Update();
        var rows = ChatSession.Display;
        if (ChatSession.Video == streams[index] && ChatSession.Status == ConnectionState.Live)
        {
          Check(rows.Length is > 0 and <= ChatLine.Capacity, "This probe needs active, readable chats");
          return timer.ElapsedMilliseconds;
        }
        if (uninterrupted)
          Check(
            rows.Length != 0 && ChatSession.Video == streams[index - 1],
            "Lost the working chat before the replacement was ready"
          );
        Check(
          ChatSession.Status is not (ConnectionState.RateLimited or ConnectionState.Forbidden),
          "Service requested a pause"
        );
        Thread.Sleep(10);
      }
      throw new TimeoutException("Timed out waiting for room " + (index + 1) + " (" + ChatSession.Status + ")");
    }

    Start();
    try
    {
      Check(ChatSession.Connect(source), "Start public chat");
      long first = AwaitRoom(0);
      string pinned = "channel/" + tab.ChannelId;
      Check(
        preference != null && preference.EndsWith("|" + tab.ChannelId, StringComparison.Ordinal),
        "Pin a stable channel"
      );
      for (int index = 1; index <= 2; index++)
      {
        // Change the listing immediately after the last room opens. Exercise
        // the real idle and restart timers without using the manual button.
        var previous = ChatSession.Display;
        tab.Listed = streams.Take(index + 1).Reverse().ToArray();
        long ms = AwaitRoom(index, true);
        long seen = Volatile.Read(ref tab.FirstSeen[index + 1]);
        Check(seen > 0, "The automatic check observed the replacement");
        long opening = (long)Stopwatch.GetElapsedTime(seen).TotalMilliseconds;
        Check(!ChatSession.Display.Any(previous.Contains), "The new window contains no rows from its predecessor");
        Console.WriteLine(
          $"Live handover: room {index} to {index + 1} automatic in {ms} ms, {opening} ms after detection, uninterrupted"
        );
      }

      ChatSession.PlacementChanged(false);
      ChatSession.Update();
      Check(!ChatSession.Active && ChatSession.Display.Length == 0, "Suspend after removing the placement");
      ChatSession.PlacementChanged(true);
      long resume = AwaitRoom(2);
      Check(resolved == pinned, "Resume by channel ID");
      ChatSession.Stop();
      Start();
      ChatSession.PlacementChanged(true);
      long restart = AwaitRoom(2);
      Check(resolved == pinned, "Restore the channel after a cold session start");
      Console.WriteLine(
        $"Live handover: initial {first} ms, placement resume {resume} ms, session restart {restart} ms"
      );
      ChatSession.Disconnect();
      Check(preference == "" && !ChatSession.Active, "Manual disconnect forgets the channel");
    }
    finally
    {
      ChatSession.Stop();
    }
  }
}
