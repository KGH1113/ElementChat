using System;
using System.Threading;
using System.Threading.Tasks;

namespace ElementChat.YouTube.LiveChat;

// One stream's chat as a source of pages. The defaults are for a source that
// cannot be notified of new messages: it only polls.
internal interface IYouTubeApi : IDisposable
{
  Task<string> ResolveAsync(string videoId, CancellationToken cancel);
  Task<YouTubePage> ReadAsync(string chatId, string pageToken, CancellationToken cancel);

  // Returns when the page after this one is worth asking for. Timed rests go
  // through delay, so that the caller owns the clock.
  Task WaitAsync(YouTubePage page, Func<int, CancellationToken, Task> delay, CancellationToken cancel) =>
    delay(Math.Max(1000, page.IntervalMs), cancel);

  // Read on the game thread while the reader runs.
  bool PushReady => false;
  int Wakeups => 0;
}
