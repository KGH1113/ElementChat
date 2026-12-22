using System;
using System.Threading;
using System.Threading.Tasks;

namespace ElementChat.YouTube.Channels;

internal interface IChannelDirectory : IDisposable
{
  string ChannelId { get; }
  Task<string[]> LiveAsync(CancellationToken cancel);
}
