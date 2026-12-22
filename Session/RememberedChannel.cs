using ElementChat.YouTube.Channels;

namespace ElementChat.Session;

// The channel the player chose to follow, stored as "source|channelId". The ID is added once the
// channel has resolved, so a later run finds it even if the handle has changed.
internal sealed class RememberedChannel
{
  private const int MaxStoredLength = 256;
  private readonly IChatPreferences _preferences;
  private string _channelId = "";

  // What the player typed, normalized; empty when nothing is remembered.
  public string Source { get; private set; } = "";
  public bool Exists => Source.Length != 0;

  // What the channel directory opens.
  public string Path => _channelId.Length == 0 ? Source : "channel/" + _channelId;

  public RememberedChannel(IChatPreferences preferences)
  {
    _preferences = preferences;
    Load(preferences.Channel);
  }

  private void Load(string stored)
  {
    if (string.IsNullOrEmpty(stored) || stored.Length > MaxStoredLength)
      return;
    string[] parts = stored.Split('|');
    Source = YouTubeInput.Channel(parts[0]) ?? "";
    if (Exists && parts.Length == 2 && YouTubeInput.IsChannelId(parts[1]))
      _channelId = parts[1];
  }

  public void Remember(string source)
  {
    Source = source;
    _channelId = "";
    _preferences.Channel = source;
  }

  // The first ID stays: it is what the player's choice resolved to.
  public void Pin(string channelId)
  {
    if (_channelId.Length != 0 || channelId == null)
      return;
    _channelId = channelId;
    _preferences.Channel = Source + "|" + channelId;
  }

  public void Forget()
  {
    if (!Exists)
      return;
    Source = _channelId = "";
    _preferences.Channel = "";
  }
}
