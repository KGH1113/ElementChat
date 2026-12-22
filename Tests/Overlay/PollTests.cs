using System;
using ElementChat.Chat;
using ElementChat.Overlay.Body;
using ElementChat.Overlay.Feed;
using ElementChat.Overlay.Settings;
using ElementChat.Session;
using ElementChat.Tests.Support;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Overlay;

internal static class PollTests
{
  public static void Run()
  {
    using var session = TestSessions.Create();
    CurrentChat.Session = session;
    try
    {
      session.Tick(100);
      var stage = new ChatStage();
      var poll = new ChatPoll(stage);
      var settings = new ChatSettings();
      Check(poll.Read(settings, false, false).Count == 0, "The game never shows a sample");
      Check(poll.Read(settings, true, false).Count == settings.Rows, "A preview has the sample without a chat");

      settings.Sample = ChatSampleMode.Specimen;
      settings.Rows = 3;
      var specimen = ChatSamples.Specimen(false);
      Check(poll.Read(settings, true, false).Rows[^1].Line == specimen[^1], "A look's preview shows the specimen");

      settings.Sample = ChatSampleMode.Mirror;
      var editing = new ChatStage();
      editing.Play(false);
      ChatStage.Editing = editing;
      var mirrored = poll.Read(settings, true, false);
      Check(
        mirrored.Count == 1 && mirrored.Rows[^1].Line == ChatSamples.For(false)[0],
        "The second scene shows what the editing screen's stage shows"
      );
      editing.ShowLive(false);
      Check(!editing.Playing, "Showing the stream stops an arriving sample");
    }
    finally
    {
      ChatStage.Editing = null;
      CurrentChat.Session = IdleChatSession.Instance;
    }
    Console.WriteLine("PASS  The game reads only the chat; previews read the specimen or a stage");
  }
}
