using System;
using ElementChat.Bootstrap;
using ElementChat.Updates;
using UnityModManagerNet;

namespace ElementChat;

// UMM's entry and nothing else. The launcher calls it for the version it picked.
public static class Main
{
  private static ChatMod _mod;

  public static bool Load(UnityModManager.ModEntry mod)
  {
    ModEntryAssembly.Use(mod, typeof(Main).Assembly, mod.Logger.Warning);
    var updates = new ModUpdates(mod.Path, mod.Logger.Warning);
    mod.OnGUI = _ => UpdatePanel.Draw(updates);
    // Element brings ElementKit. Failing without it would make the launcher take a new version for a broken one
    // and never offer it again, so the mod starts, does nothing and says what is missing.
    if (Type.GetType("ElementKit.Kit, ElementKit") == null)
    {
      mod.Info.DisplayName += " <color=red>[Needs Element]</color>";
      return true;
    }
    _mod ??= new ChatMod(mod.Logger.Warning);
    mod.OnToggle = Toggle;
    mod.OnUpdate = (entry, _) =>
    {
      if (entry.Active)
        _mod.Tick();
    };
    mod.OnUnload = entry => Toggle(entry, false);
    // Some versions of UMM skip the first enable notification.
    return Toggle(mod, true);
  }

  private static bool Toggle(UnityModManager.ModEntry mod, bool enabled)
  {
    if (enabled)
      _mod.Start();
    else
      _mod.Stop();
    return true;
  }
}
