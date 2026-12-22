using System;
using ElementChat.Replay;
using ElementChat.Session;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.LiveChat;

namespace ElementChat.Tests.Support;

// A session with the mod's own parts wherever a test does not replace one.
internal static class TestSessions
{
  public static ChatSession Create(
    Func<bool> hasPlacedOverlay = null,
    IChatPreferences preferences = null,
    Func<string, IChannelDirectory> directory = null,
    Func<IYouTubeApi> chat = null,
    Action<string> log = null
  ) =>
    new(
      preferences ?? new MemoryPreferences(),
      new ChatReplay(log ?? Console.WriteLine),
      hasPlacedOverlay,
      directory ?? (source => new ChannelDirectory(source)),
      chat ?? (() => new YouTubeApi())
    );
}
