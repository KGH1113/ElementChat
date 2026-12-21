using System;
using UnityEngine;
using UnityModManagerNet;

namespace ElementChat;

public static class Main
{
  private const string RecordPreference = "ElementChat.SaveChatInReplays";

  private const string ChannelPreference = "ElementChat.AutoChannel";
  private static IDisposable _placement;

  public static bool Load(UnityModManager.ModEntry mod)
  {
    mod.OnToggle = Toggle;
    mod.OnUpdate = (entry, _) =>
    {
      if (entry.Active)
        ChatSession.Update();
    };
    mod.OnUnload = entry => Toggle(entry, false);
    // Some versions of UMM skip the first enable notification.
    return Toggle(mod, true);
  }

  // Watch applied placements, independent of editor previews. A hidden HUD
  // still has a placed element, so recording continues normally.
  private static bool HasPlacedOverlay()
  {
    var layouts = ElementKit.Kit.Current?.Settings?.OverlayLayouts;
    if (layouts != null)
      for (int i = 0; i < layouts.Count; i++)
        if (layouts[i].Enabled && layouts[i].TemplateId == "ElementChat/youtube-chat")
          return true;
    return false;
  }

  private static bool Toggle(UnityModManager.ModEntry mod, bool enabled)
  {
    if (enabled)
    {
      ChatSession.Start(
        message => mod.Logger.Warning(message),
        HasPlacedOverlay,
        PlayerPrefs.GetInt(RecordPreference, 1) == 1,
        record =>
        {
          try
          {
            PlayerPrefs.SetInt(RecordPreference, record ? 1 : 0);
          }
          catch (PlayerPrefsException)
          {
            mod.Logger.Warning("Could not remember the chat recording preference for the next launch.");
          }
        },
        PlayerPrefs.GetString(ChannelPreference, ""),
        source =>
        {
          try
          {
            if (string.IsNullOrEmpty(source))
              PlayerPrefs.DeleteKey(ChannelPreference);
            else
              PlayerPrefs.SetString(ChannelPreference, source);
          }
          catch (PlayerPrefsException)
          {
            mod.Logger.Warning("Could not save the automatic YouTube channel preference.");
          }
        }
      );
      _placement ??= ElementKit.Kit.Watch(_ => HasPlacedOverlay(), (_, placed) => ChatSession.PlacementChanged(placed));
    }
    else
    {
      _placement?.Dispose();
      _placement = null;
      ChatSession.Stop();
    }
    return true;
  }
}
