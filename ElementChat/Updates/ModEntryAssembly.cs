using System;
using System.Linq;
using System.Reflection;
using UnityModManagerNet;

namespace ElementChat.Updates;

// UMM starts the launcher, so its entry for this mod names the launcher's assembly. Element looks for a mod's
// overlay elements in the assembly the entry names, so the entry is pointed at the version the launcher started.
internal static class ModEntryAssembly
{
  public static void Use(UnityModManager.ModEntry mod, Assembly started, Action<string> warn)
  {
    if (mod.Assembly == started)
      return;
    // The field behind ModEntry.Assembly, which has no setter: the only one of its type.
    var field = typeof(UnityModManager.ModEntry)
      .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
      .FirstOrDefault(candidate => candidate.FieldType == typeof(Assembly));
    field?.SetValue(mod, started);
    if (mod.Assembly != started)
      warn("This UnityModManager doesn't let Element find the chat. Update UnityModManager to show it in the game.");
  }
}
