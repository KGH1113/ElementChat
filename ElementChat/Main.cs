using ElementChat.Bootstrap;
using UnityModManagerNet;

namespace ElementChat;

// UMM's entry and nothing else.
public static class Main
{
  private static ChatMod _mod;

  public static bool Load(UnityModManager.ModEntry mod)
  {
    _mod ??= new ChatMod(message => mod.Logger.Warning(message));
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
