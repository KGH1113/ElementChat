using System;
using System.Collections.Generic;
using ElementChat.Chat;
using ElementChat.Replay;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Replay;

// The recorder without TUFReplay. Events are copied as they arrive, since it reuses them.
internal static class ReplayRecorderTests
{
  private sealed class Run : IReplayRun
  {
    public readonly List<string> Events = new();
    public object Last;
    public bool Recording = true,
      Full,
      Broken;

    public bool IsRecording => Recording;

    public bool AddEvent(object value)
    {
      if (Broken)
        throw new InvalidOperationException("broken store");
      if (Full)
        return false;
      Last = value;
      Events.Add(
        value is ReplayDelta delta
          ? $"{string.Join(",", delta.Retained)}|{string.Join(",", Array.ConvertAll(delta.Added, x => x.Text))}"
          : string.Join(",", ((ReplayExpiry)value).Ages)
      );
      return true;
    }
  }

  public static void Execute()
  {
    var run = new Run();
    var warnings = new List<string>();
    bool playing = false;
    var recorder = new ReplayRecorder(run, () => playing, new ReplayWarning(warnings.Add));
    var a = new ChatLine { Text = "a", ArrivedMs = 100 };
    var b = new ChatLine { Text = "b", ArrivedMs = 200 };
    var c = new ChatLine { Text = "c", ArrivedMs = 300 };

    recorder.Publish(Array.Empty<ChatLine>(), 0);
    Check(run.Events.Count == 0 && recorder.StartRun() == null, "An empty chat writes nothing");
    recorder.Publish(new[] { a, b }, 200);
    recorder.Publish(new[] { a, b }, 201);
    Check(run.Events.Count == 1 && run.Events[0] == "|a,b", "Only a changed page is an event");
    recorder.Publish(new[] { b, c }, 300);
    Check(run.Events[1] == "1|c", "Survivors are indices, new rows follow");
    var added = ((ReplayDelta)run.Last).Added[0];
    Check(added.Text == null && added.Name == null && added.Amount == null, "Stored strings are released");
    var page = recorder.StartRun();
    Check(page.Lines.Length == 2 && page.Lines[0].AgeMs == 100, "A run starts with the recordable page");

    recorder.Advance(1000);
    recorder.Expire();
    recorder.Expire();
    Check(run.Events.Count == 3 && run.Events[2] == "800,700", "One expiry marker for one time");

    playing = true;
    recorder.Publish(new[] { a }, 1100);
    Check(run.Events.Count == 3, "Nothing is written during a replay");
    playing = false;
    run.Recording = false;
    recorder.Publish(new[] { a, b }, 1200);
    Check(run.Events.Count == 3, "Nothing is written while no run records");
    run.Recording = true;

    recorder.Enabled = false;
    Check(run.Events.Count == 4 && run.Events[3] == "|", "Opting out clears the recorded chat");
    recorder.Publish(new[] { a, b, c }, 1300);
    recorder.Enabled = true;
    var d = new ChatLine { Text = "d", ArrivedMs = 1400 };
    recorder.Publish(new[] { b, c, d }, 1400);
    Check(run.Events.Count == 5 && run.Events[4] == "|d", "Rows seen while opted out stay out");

    run.Full = true;
    recorder.Publish(new[] { d, a }, 1500);
    run.Full = false;
    recorder.Publish(new[] { d, a, b }, 1600);
    Check(recorder.LimitReached && run.Events.Count == 5, "A full run takes no more events");
    Check(warnings.Count == 0, "A full run is not a failure");
    recorder.StartRun();
    Check(!recorder.LimitReached, "A new run has a new budget");

    run.Broken = true;
    recorder.Publish(new[] { a }, 1700);
    recorder.StartRun();
    recorder.Publish(new[] { b }, 1800);
    Check(recorder.LimitReached && warnings.Count == 1, "A failing store stops the run and warns once");
  }
}
