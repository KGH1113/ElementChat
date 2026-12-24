using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityModManagerNet;

// One start of the game as far as UMM goes: its real ModEntry reads and loads the mod in a scratch folder.
// Nothing of Unity, the game or Element runs, so the mod starts, finds no Element and leaves it at that.
// Launch.dll <UMM's folder> <the game's Managed folder> <the mod's folder>
internal static class Launch
{
  private static string[] _libraries;

  private static void Main(string[] arguments)
  {
    _libraries = arguments.Take(2).ToArray();
    AppDomain.CurrentDomain.AssemblyResolve += Resolve;
    Start(arguments[2]);
  }

  private static Assembly Resolve(object sender, ResolveEventArgs asked)
  {
    string file = new AssemblyName(asked.Name).Name + ".dll";
    string path = _libraries.Select(folder => Path.Combine(folder, file)).FirstOrDefault(File.Exists);
    return path == null ? null : Assembly.LoadFrom(path);
  }

  private static void Start(string folder)
  {
    var info = JObject.Parse(File.ReadAllText(Path.Combine(folder, "Info.json"))).ToObject<UnityModManager.ModInfo>();
    var entry = new UnityModManager.ModEntry(info, folder + Path.DirectorySeparatorChar);
    UnityModManager.modEntries.Add(entry);
    var clock = Stopwatch.StartNew();
    bool loaded = entry.Load();
    var started = new JObject
    {
      ["loaded"] = loaded,
      ["milliseconds"] = clock.ElapsedMilliseconds,
      ["version"] = info.Version,
      ["name"] = info.DisplayName,
      // Where the assembly UMM's entry names came from. Element looks for a mod's elements in that one.
      ["assembly"] = entry.Assembly?.Location,
      ["report"] = AppDomain.CurrentDomain.GetData(info.Id + ".UpdateReport") is string report ? JToken.Parse(report) : null,
    };
    Console.WriteLine("STARTED " + started.ToString(Formatting.None));
  }
}
