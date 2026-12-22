using System;
using System.Collections.Generic;
using ElementChat.Chat;
using ElementChat.Editing.Connection;
using ElementChat.Session;
using ElementChat.Tests.Support;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Editing;

internal static class ConnectionTests
{
  private const string Link = "https://youtu.be/a_b-Cd12x3Z";

  public static void Run()
  {
    Classify();
    Form();
    Commands();
    Words();
    Rules();
    Console.WriteLine("PASS  Connection panel: input, field, commands, texts and rules");
  }

  private static void Classify()
  {
    void Is(string text, InputKind kind) => Check(SourceInput.Kind(text) == kind, "kind of " + text);
    Is("", InputKind.Nothing);
    Is("  ", InputKind.Nothing);
    Is(Link, InputKind.Video);
    Is("@Daybreak", InputKind.Channel);
    Is("@", InputKind.Nothing);
    Is("ab", InputKind.Nothing);
    Is("Daybreak", InputKind.NameHelp);
    Is("https://youtube.com.evil.invalid/@example", InputKind.LinkHelp);
  }

  private static void Form()
  {
    var form = new ConnectionForm("@Daybreak");
    Check(form.Input.Value == "@Daybreak" && form.Holds.Value == InputKind.Channel, "the source is back");
    form.Type("Daybreak");
    Check(form.Holds.Value == InputKind.NameHelp, "typing reclassifies");
    Check(!form.Paste("nothing to use") && form.Input.Value == "@Daybreak", "a useless paste changes nothing");
    Check(
      form.Paste(Link) && form.Input.Value == "a_b-Cd12x3Z" && form.Holds.Value == InputKind.Video,
      "paste a stream link"
    );
    Check(
      form.Paste("https://www.youtube.com/@Daybreak/live") && form.Holds.Value == InputKind.Channel,
      "paste a channel"
    );
  }

  private static void Commands()
  {
    var notices = new List<(string Message, bool Warning)>();
    int shakes = 0;
    var text = new ConnectionText((ko, en) => en);
    var form = new ConnectionForm("");
    var commands = new ConnectionCommands(form, text, (m, w) => notices.Add((m, w)), () => shakes++);
    var before = CurrentChat.Session;
    var session = TestSessions.Create(directory: _ => throw new InvalidOperationException("offline"));
    CurrentChat.Session = session;
    try
    {
      commands.Paste("nothing to use");
      Check(shakes == 1 && notices[0] == (text.NothingToPaste, true), "refuse an empty paste");
      form.Input.Value = "Daybreak";
      commands.Connect();
      Check(shakes == 2 && notices[1] == (text.NothingToConnect, true), "refuse what is no source");
      commands.CheckNow();
      Check(notices.Count == 2, "nothing to check");
      form.Input.Value = "https://www.youtube.com/@Daybreak/streams";
      commands.Connect();
      Check(
        session.IsChannel && form.Input.Value == "@Daybreak" && notices[2] == (text.ChannelSaved, false),
        "a channel is saved and shown as understood"
      );
      commands.Disconnect();
      Check(!session.Active && notices[3] == (text.AutoConnectOff, false), "disconnecting a channel says so");
      commands.Disconnect();
      Check(notices.Count == 4 && shakes == 2, "nothing more to say");
    }
    finally
    {
      CurrentChat.Session = before;
      session.Dispose();
    }
  }

  private static void Words()
  {
    var ko = new ConnectionText((korean, english) => korean);
    var en = new ConnectionText((korean, english) => english);
    Check(ko.Connect == "연결" && en.Connect == "Connect", "both languages");
    Check(en.Problem(ConnectionState.Live, true, 0).Length == 0, "no problem while live");
    Check(en.Problem(ConnectionState.RateLimited, true, 65).Contains("1:05"), "cooldown countdown");
    Check(en.Problem(ConnectionState.RateLimited, true, 0) == "Checking again…", "cooldown over");
    Check(ko.Problem(ConnectionState.RateLimited, true, 65).Contains("1:05 뒤에"), "cooldown countdown in Korean");
    Countdown(en);
    Check(en.Doing(ConnectionState.Live, true, true).Length == 0, "live says so with its tag");
    Check(en.Doing(ConnectionState.Connecting, false, false) == "Finding the channel…", "finding");
    Check(en.Saving(false, true) == "Replays save chat with TUFReplay", "no TUFReplay wins");
  }

  // The countdown is read every frame, so it makes the shown string (and boxes its two numbers), no other.
  private static void Countdown(ConnectionText text)
  {
    const int reads = 1000;
    int length = text.Problem(ConnectionState.RateLimited, true, 65).Length;
    long before = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < reads; i++)
      text.Problem(ConnectionState.RateLimited, true, 65);
    long each = (GC.GetAllocatedBytesForCurrentThread() - before) / reads;
    Check(each <= 2 * length + 96, "one string per countdown read, not " + each + " B");
  }

  private static void Rules()
  {
    Check(ConnectionRules.Shows(true, true) == BarContent.Replaying, "replay first");
    Check(ConnectionRules.Shows(true, false) == BarContent.Connected, "connected");
    Check(ConnectionRules.Shows(false, false) == BarContent.Field, "field");
    Check(!ConnectionRules.Lit(ConnectionState.Idle, false, false), "hollow lamp");
    Check(ConnectionRules.Busy(ConnectionState.Retrying, true, false), "breathing lamp");
    Check(!ConnectionRules.CanCheck(ConnectionState.RateLimited), "no checking during a cooldown");
  }
}
