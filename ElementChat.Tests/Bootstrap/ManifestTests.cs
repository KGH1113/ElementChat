using System;
using System.IO;
using System.Reflection;
using System.Text.Json;
using ElementChat.Bootstrap;
using ElementChat.Overlay;
using ElementChat.Overlay.Settings;
using ElementChat.Session;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Bootstrap;

internal static class ManifestTests
{
  public static void Run()
  {
    using var info = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Info.json")));
    string Read(string property) => info.RootElement.GetProperty(property).GetString();
    var assembly = typeof(ChatSession).Assembly;
    Check(
      assembly.GetName().Name + ".dll" == Read("AssemblyName")
        && assembly.GetName().Version.ToString(3) == Read("Version"),
      "assembly name/version mismatch"
    );
    Check(
      Read("EntryMethod") == typeof(ElementChat.Main).FullName + "." + nameof(ElementChat.Main.Load)
        && typeof(ElementChat.Main).GetMethod("Load")?.ReturnType == typeof(bool),
      "UMM entry"
    );
    var element = typeof(ChatElement).GetCustomAttribute<ElementKit.ElementAttribute>();
    Check(
      element != null
        && Read("Id") + "/" + element.Key == "ElementChat/youtube-chat"
        && element.BuiltWith == ElementKit.Kit.ApiVersion
        && element.Scales
        && !element.ScreenSurface,
      "ElementKit registration"
    );
    Check(Read("Id") + "/" + element.Key == OverlayPlacement.TemplateId, "placements are looked up under the element");
    Check(
      Array.TrueForAll(
        typeof(ChatSettings).GetFields(),
        f => !f.Name.Contains("Key") && !f.Name.Contains("Video") && !f.Name.Contains("Token")
      ),
      "session leaks into settings"
    );
  }
}
