using System;
using System.Runtime.CompilerServices;
using ElementChat.Chat;
using ElementChat.Session;

namespace ElementChat.Overlay.Feed;

// The sample arriving one message at a time, for whoever asks: an editing screen's stage
// (ChatStage) plays it for its own previews. Other placements, live recording and replay
// never see this sequence, and a replay that starts playing ends it.
internal sealed class SamplePlayback
{
  private const long StepMs = 1150;
  private static readonly ConditionalWeakTable<object, SamplePlayback> Sessions = new();
  private readonly ChatLine[][] _pages;
  private readonly long _startMs;

  private SamplePlayback(ChatLine[] source, long startMs)
  {
    _startMs = startMs;
    _pages = new ChatLine[source.Length][];
    for (int i = 0; i < source.Length; i++)
    {
      var page = _pages[i] = new ChatLine[i + 1];
      Array.Copy(source, page, i + 1);
    }
  }

  public static void Toggle(object editor, bool korean)
  {
    if (!Sessions.Remove(editor))
      Sessions.Add(editor, new SamplePlayback(ChatSamples.For(korean), CurrentChat.Session.NowMs));
  }

  public static ChatLine[] Read(object editor)
  {
    if (!Sessions.TryGetValue(editor, out var playing))
      return null;
    long elapsed = CurrentChat.Session.NowMs - playing._startMs;
    if (elapsed < 0 || elapsed >= playing._pages.Length * StepMs || CurrentChat.Session.Playing)
    {
      Sessions.Remove(editor);
      return null;
    }
    return playing._pages[elapsed / StepMs];
  }
}
