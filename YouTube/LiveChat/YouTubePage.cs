using System;
using System.Collections.Generic;

namespace ElementChat.YouTube.LiveChat;

// One answer from the chat: what happened, and where and when to ask next.
internal sealed class YouTubePage
{
  public string NextToken = "";
  public int IntervalMs = 5000;
  public bool HasContinuation => !string.IsNullOrEmpty(NextToken);

  // Invalidation pages sometimes advertise a multi-minute wait. Even a
  // half-open push socket must have a bounded way back to a fresh page.
  internal const int MaxIntervalMs = 30000;
  public string Topic;
  public IReadOnlyList<YouTubeItem> Items = Array.Empty<YouTubeItem>();
}
