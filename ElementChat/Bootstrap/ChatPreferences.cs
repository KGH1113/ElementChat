using System;
using ElementChat.Session;
using UnityEngine;

namespace ElementChat.Bootstrap;

// The player's choices in PlayerPrefs. Failing to save one only costs it on the next launch.
internal sealed class ChatPreferences : IChatPreferences
{
  private const string RecordPreference = "ElementChat.SaveChatInReplays";
  private const string ChannelPreference = "ElementChat.AutoChannel";
  private readonly Action<string> _warn;

  public ChatPreferences(Action<string> warn) => _warn = warn;

  public bool SaveChatInReplays
  {
    get => PlayerPrefs.GetInt(RecordPreference, 1) == 1;
    set
    {
      try
      {
        PlayerPrefs.SetInt(RecordPreference, value ? 1 : 0);
      }
      catch (PlayerPrefsException)
      {
        _warn("Could not remember the chat recording preference for the next launch.");
      }
    }
  }

  public string Channel
  {
    get => PlayerPrefs.GetString(ChannelPreference, "");
    set
    {
      try
      {
        if (string.IsNullOrEmpty(value))
          PlayerPrefs.DeleteKey(ChannelPreference);
        else
          PlayerPrefs.SetString(ChannelPreference, value);
      }
      catch (PlayerPrefsException)
      {
        _warn("Could not save the automatic YouTube channel preference.");
      }
    }
  }
}
