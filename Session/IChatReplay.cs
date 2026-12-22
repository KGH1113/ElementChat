using System;
using ElementChat.Chat;

namespace ElementChat.Session;

// What the session needs of chat in replays.
internal interface IChatReplay : IDisposable
{
  bool Available { get; }
  bool Playing { get; }
  bool LimitReached { get; }
  bool Record { get; set; }
  ChatLine[] Display { get; }
  long NowMs { get; }

  void Tick(long liveMs);
  void Publish(ChatLine[] lines, long liveMs);
  void Expire();
}
