using System;
using ElementChat.Tests.Bootstrap;
using ElementChat.Tests.Chat;
using ElementChat.Tests.Editing;
using ElementChat.Tests.Overlay;
using ElementChat.Tests.Replay;
using ElementChat.Tests.Session;
using ElementChat.Tests.Updates;
using ElementChat.Tests.YouTube;

namespace ElementChat.Tests;

// The suites, in the order they run.
internal static class Program
{
  public static void Main()
  {
    ManifestTests.Run();
    ArchitectureTests.Run();
    UpdateTests.Run();
    ChatTextTests.Run();
    ChannelInputTests.Run();
    ConnectionTests.Run();
    DirectoryTests.Run().GetAwaiter().GetResult();
    YouTubeTests.Run();
    WebCancellationTests.Run().GetAwaiter().GetResult();
    ParserBenchmarks.Run();
    PushTests.Run().GetAwaiter().GetResult();
    PollerTests.Run();
    ReplayTests.Run();
    FeedTests.Run();
    PaletteTests.Run();
    RememberedChannelTests.Run();
    PlacementPauseTests.Run();
    ChatSnapshotTests.Run();
    ChatConnectionsTests.Run();
    LookTests.Run();
    PresetTests.Run();
    PollTests.Run();
    ChatSessionTests.Run();
    FollowTests.Run();
    FollowSessionTests.Run();
    LiveHandoverTests.Run();
    LiveSessionTests.Run();
    LiveLatencyTests.Run().GetAwaiter().GetResult();
    InstalledReplayTests.Run();
    Console.WriteLine(
      "PASS  Input, public web chat, polling, moderation, cancellation, replay callbacks and game thread"
    );
  }
}
