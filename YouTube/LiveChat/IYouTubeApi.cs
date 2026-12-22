using System;
using System.Threading;
using System.Threading.Tasks;

namespace ElementChat.YouTube.LiveChat;

internal interface IYouTubeApi : IDisposable
{
  Task<string> ResolveAsync(string videoId, CancellationToken cancel);
  Task<YouTubePage> ReadAsync(string chatId, string pageToken, CancellationToken cancel);
}
