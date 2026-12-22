using System;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.YouTube.Web;

namespace ElementChat.YouTube.LiveChat;

// The push subscription of the chat being read. It is opened when a page first
// names the expected topic, and replaced when the popout hands out another one.
internal sealed class ChatSignal : IDisposable
{
  private readonly YouTubeHttp _http;
  private string _config,
    _topic;
  private ChatPush _push;
  public string Failure => _push?.Failure;
  public bool Ready => _push?.Ready == true;
  public int Wakeups => _push?.Wakeups ?? 0;

  public ChatSignal(YouTubeHttp http) => _http = http;

  public void Expect(string signalConfig, string chatTopic)
  {
    if (_topic != chatTopic || _config != signalConfig)
    {
      _push?.Dispose();
      _push = null;
    }
    _config = signalConfig;
    _topic = chatTopic;
  }

  public Task WaitAsync(YouTubePage page, Func<int, CancellationToken, Task> delay, CancellationToken cancel)
  {
    if (string.IsNullOrEmpty(_config) || page.Topic != _topic)
      return delay(ChatPush.TimeoutMs(page.IntervalMs, false), cancel);
    _push ??= new ChatPush(_http, _config, page.Topic);
    return _push.WaitAsync(page.IntervalMs, cancel);
  }

  public void Dispose() => _push?.Dispose();
}
