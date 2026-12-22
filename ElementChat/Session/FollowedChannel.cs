using System;
using ElementChat.Chat;
using ElementChat.YouTube.Channels;

namespace ElementChat.Session;

// One run of following the remembered channel: tells the follower how the chats went, and opens and
// swaps connections as it chooses streams. Game thread.
internal sealed class FollowedChannel : IDisposable
{
  private readonly ChannelFollower _follower;
  private readonly RememberedChannel _remembered;
  private readonly ChatConnections _connections;

  public ConnectionState State => _follower.State;
  public string Video => _follower.Video;
  public bool HasJoined => _follower.HasJoined;

  public FollowedChannel(
    Func<string, IChannelDirectory> directory,
    RememberedChannel remembered,
    ChatConnections connections,
    long nowMs
  )
  {
    _remembered = remembered;
    _connections = connections;
    string path = remembered.Path;
    _follower = new ChannelFollower(() => directory(path));
    _follower.Tick(nowMs);
  }

  public int RetrySeconds(long nowMs) => _follower.RetrySeconds(nowMs);

  public bool CanRefresh(long nowMs) => _follower.CanRefresh(nowMs);

  public void Refresh(long nowMs) => _follower.Refresh(nowMs);

  // The current chat is still running; previous is what the session last showed of it.
  public void Observe(ConnectionState state, ConnectionState previous, long nowMs)
  {
    if (state == ConnectionState.Live)
      _follower.Joined();
    if (state == ConnectionState.Retrying && previous != state)
      _follower.Refresh(nowMs);
  }

  public void Lost(long nowMs, ConnectionState reason, int retryAfterMs) => _follower.Lost(nowMs, reason, retryAfterMs);

  public void Advance(long nowMs)
  {
    RejectStoppedCandidate(nowMs);
    _follower.Tick(nowMs);
    _remembered.Pin(_follower.ChannelId);
    ShowSelectedVideo();
    _connections.OpenNext(_follower.Candidate);
    PromoteLiveCandidate(nowMs);
  }

  private void RejectStoppedCandidate(long nowMs)
  {
    if (_connections.OpeningState is not { } state || !ChatConnections.Stopped(state))
      return;
    _follower.Reject(nowMs, state, _connections.OpeningRetryAfterMs);
    _connections.DropNext();
  }

  private void ShowSelectedVideo()
  {
    string video = _follower.Video;
    if (video == _connections.Video)
      return;
    if (_connections.OpeningVideo == video)
    {
      _connections.HandOver();
      return;
    }
    _connections.Close();
    if (video.Length != 0)
      _connections.Open(video);
  }

  private void PromoteLiveCandidate(long nowMs)
  {
    if (_connections.OpeningState != ConnectionState.Live)
      return;
    _follower.Promote(nowMs);
    _connections.HandOver();
  }

  public void Dispose() => _follower.Dispose();
}
