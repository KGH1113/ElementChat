using System;
using ElementChat.Chat;
using ElementChat.Session;

namespace ElementChat.Overlay.Feed;

// The sample arriving one message at a time, for whoever owns one: an editing screen's stage
// (ChatStage) plays it for its own previews. Other placements, live recording and replay
// never see this sequence, and a replay that starts playing ends it.
internal sealed class SamplePlayback
{
  private const long StepMs = 1150;

  // The sample up to each of its messages, made at the start so reading allocates nothing; null while stopped.
  private ChatLine[][] _pages;
  private long _startMs;

  /// <summary>Starts from the first message, or stops.</summary>
  public void Toggle(bool korean)
  {
    if (_pages != null)
    {
      _pages = null;
      return;
    }
    ChatLine[] source = ChatSamples.For(korean);
    _pages = new ChatLine[source.Length][];
    for (int i = 0; i < source.Length; i++)
    {
      var page = _pages[i] = new ChatLine[i + 1];
      Array.Copy(source, page, i + 1);
    }
    _startMs = CurrentChat.Session.NowMs;
  }

  /// <summary>The messages that have arrived; null while stopped.</summary>
  public ChatLine[] Read()
  {
    if (_pages == null)
      return null;
    long elapsed = CurrentChat.Session.NowMs - _startMs;
    if (elapsed < 0 || elapsed >= _pages.Length * StepMs || CurrentChat.Session.Playing)
    {
      _pages = null;
      return null;
    }
    return _pages[elapsed / StepMs];
  }
}
