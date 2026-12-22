using System;
using System.Collections.Concurrent;
using System.Threading;
using ElementChat.Chat;
using ElementChat.Session;
using ElementChat.Tests.Support;
using static ElementChat.Tests.Support.Asserts;
using static ElementChat.Tests.Support.FollowFixture;

namespace ElementChat.Tests.Session;

internal static class ChatConnectionsTests
{
  public static void Run()
  {
    var chats = new ConcurrentDictionary<string, Stream>();
    var snapshot = new ChatSnapshot(new ElementChat.Replay.ChatReplay(Console.WriteLine), false);
    var connections = new ChatConnections(() => new Stream(chats), snapshot);
    void Until(Func<bool> ok, string what) => Check(SpinWait.SpinUntil(ok, 3000), what);
    try
    {
      connections.Open(A);
      Until(() => chats.ContainsKey(A), "Open the shown room");
      chats[A].Deliver("first");
      Until(() => connections.State == ConnectionState.Live, "First room live");
      snapshot.Publish(connections.Take());

      connections.OpenNext(B);
      Until(() => chats.ContainsKey(B), "Open the next room");
      var b = chats[B];
      connections.OpenNext(B);
      Check(connections.Video == A && connections.OpeningVideo == B, "Same candidate keeps its connection");
      b.Deliver("second");
      Until(() => connections.OpeningState == ConnectionState.Live, "Next room live");
      var shown = snapshot.Display;
      Check(shown[0].Text == "first" && chats[B] == b, "Old rows stay until the handover");

      Check(connections.HandOver() == ConnectionState.Live, "Hand over");
      Check(connections.Video == B && connections.OpeningVideo == null, "One connection left");
      Check(snapshot.Display.Length == 1 && snapshot.Display[0].Text == "second", "Swap without a blank frame");
      Until(() => chats[A].Closed, "Stop the previous room");

      connections.OpenNext(C);
      Until(() => chats.ContainsKey(C), "Open a third room");
      // The scripted first read ignores cancellation, so let it answer before withdrawing the room.
      chats[C].Deliver("third");
      Until(() => connections.OpeningState == ConnectionState.Live, "Third room live");
      connections.OpenNext(null);
      Until(() => chats[C].Closed, "Withdraw a candidate");
      connections.Close();
      Check(!connections.HasCurrent && connections.Video == "" && !snapshot.HasLiveRows, "Close and clear");
      Until(() => b.Closed, "Stop the shown room");
    }
    finally
    {
      connections.Close();
      snapshot.Dispose();
    }
  }
}
