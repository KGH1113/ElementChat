using System;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.LiveChat;

// The push subscription of the chat being read. It is opened when a page first
// names the expected topic, and replaced when the popout hands out another one.
internal sealed class ChatSignal : IDisposable
{
  private readonly YouTubeHttp http;
  private string config,
    topic;
  private ChatPush push;
  internal string Failure => push?.Failure;
  internal bool Ready => push?.Ready == true;
  internal int Wakeups => push?.Wakeups ?? 0;

  internal ChatSignal(YouTubeHttp http) => this.http = http;

  internal void Expect(string signalConfig, string chatTopic)
  {
    if (topic != chatTopic || config != signalConfig)
    {
      push?.Dispose();
      push = null;
    }
    config = signalConfig;
    topic = chatTopic;
  }

  internal Task WaitAsync(YouTubePage page, Func<int, CancellationToken, Task> delay, CancellationToken cancel)
  {
    if (string.IsNullOrEmpty(config) || page.Topic != topic)
      return delay(ChatPush.TimeoutMs(page.IntervalMs, false), cancel);
    push ??= new ChatPush(http, config, page.Topic);
    return push.WaitAsync(page.IntervalMs, cancel);
  }

  public void Dispose() => push?.Dispose();
}
