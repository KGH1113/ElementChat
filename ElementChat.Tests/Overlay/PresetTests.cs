using System;
using System.Linq;
using System.Reflection;
using ElementChat.Overlay.Settings;
using ElementKit;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Overlay;

internal static class PresetTests
{
  public static void Run()
  {
    Action<ChatSettings>[] looks =
    {
      ChatPresets.Outline,
      ChatPresets.Bubbles,
      ChatPresets.TextOnly,
      ChatPresets.Light,
      ChatPresets.List,
    };
    var paints = typeof(ChatSettings).GetFields().Where(f => f.FieldType == typeof(Paint)).ToArray();
    for (int look = 0; look < looks.Length; look++)
    {
      var first = new ChatSettings { Height = 300, Width = 700 };
      var second = new ChatSettings();
      looks[look](first);
      looks[look](second);
      Check(first.Look == look && first.Height == 300 && first.Width == 700, "A look keeps the layout");
      Check(paints.All(f => !ReferenceEquals(f.GetValue(first), f.GetValue(second))), "No two elements share a paint");

      // The same element saved before the Outline look is told apart and drawn the same.
      if (look == ChatPresets.OutlineLook)
        continue;
      var old = new ChatSettings
      {
        TextColor = first.TextColor,
        RoleColors = first.RoleColors,
        ShowBackground = first.ShowBackground,
        Fill = first.Fill,
        Rounding = first.Rounding,
        Spacing = first.Spacing,
      };
      old.Loaded();
      Check(
        old.Look == look && old.Flow == ChatFlow.Beside && old.Format == ChatSettings.CurrentFormat,
        "An old save keeps its look " + look
      );
      Check(
        paints.All(f => ((Paint)f.GetValue(old)).Color.Equals(((Paint)f.GetValue(first)).Color)),
        "An old save gets its look's paints " + look
      );
    }

    var settings = new ChatSettings { Height = 300, FontSize = 30 };
    ChatPresets.Reset(settings);
    var fresh = new ChatSettings();
    Check(settings.Height == fresh.Height && settings.FontSize == fresh.FontSize, "Reset");
    Console.WriteLine("PASS  Looks write their own paints and old saves keep the look they had");
  }
}
