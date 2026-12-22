using System;
using ElementChat.Replay;
using ElementChat.Session;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.LiveChat;

namespace ElementChat.Bootstrap;

// The composition root: makes the parts of the mod, connects them, and starts, ticks and stops the session.
internal sealed class ChatMod
{
  private readonly Action<string> _warn;
  private ChatSession _session;
  private IDisposable _placement;

  public ChatMod(Action<string> warn) => _warn = warn;

  public void Start()
  {
    if (_session == null)
    {
      _session = new ChatSession(
        new ChatPreferences(_warn),
        new ChatReplay(_warn),
        OverlayPlacement.HasPlacedOverlay,
        source => new ChannelDirectory(source),
        () => new YouTubeApi()
      );
      CurrentChat.Session = _session;
    }
    _placement ??= OverlayPlacement.Watch(placed => _session?.PlacementChanged(placed));
  }

  public void Tick() => _session?.Tick();

  public void Stop()
  {
    _placement?.Dispose();
    _placement = null;
    _session?.Dispose();
    _session = null;
    CurrentChat.Session = IdleChatSession.Instance;
  }
}
