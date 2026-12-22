using ElementChat.Overlay.Look;
using UnityEngine;

namespace ElementChat.Overlay.Settings;

/// <summary>
/// For an element saved before the Outline look (<see cref="ChatSettings.Loaded"/>):
/// the fields it never saved get the values that draw it as it was. Those
/// are the fields the Outline look added and the paints, which that version
/// could not keep through a save; they come from the look its saved numbers
/// and switches belong to.
/// </summary>
internal static class ChatMigration
{
  /// <summary>How many messages an old element showed when its save does not say.</summary>
  public const int OldRows = 6;

  /// <summary>Room for as many messages as it showed, a third of them on two lines.</summary>
  public static void Measure(ChatSettings settings, int rows, bool twoLines)
  {
    settings.Lines = twoLines ? 2 : 1;
    settings.LimitLines = true;
    float row =
      ChatMeasures.Size(settings.FontSize) * (twoLines ? 1.6f : 1.25f)
      + 2 * ChatMeasures.PadV(settings.FontSize, settings.ShowBackground)
      + ChatMeasures.Gap(settings.Spacing);
    settings.Height = Mathf.Clamp(Mathf.Ceil(row * Mathf.Clamp(rows, 1, 10) / 10) * 10, 80, 1000);
  }

  public static void Restore(ChatSettings settings)
  {
    int look = SavedLook(settings);
    ChatAppearance appearance =
      look == ChatPresets.TextOnlyLook ? ChatAppearances.TextOnly()
      : look == ChatPresets.LightLook ? ChatAppearances.Light()
      : look == ChatPresets.ListLook ? ChatAppearances.List()
      : ChatAppearances.Bubbles();
    appearance.ApplyAdditions(settings);
    appearance.ApplyPaints(settings);
    settings.Look = look;
    settings.Sample = 0;
  }

  // Which of the old looks the values that were saved belong to.
  private static int SavedLook(ChatSettings settings) =>
    !settings.ShowBackground && !settings.RoleColors && Same(settings.TextColor, Color.white) ? ChatPresets.TextOnlyLook
    : Same(settings.TextColor, ChatAppearances.LightText) ? ChatPresets.LightLook
    : settings.Fill && settings.Rounding == 4 && settings.Spacing == 2 ? ChatPresets.ListLook
    : ChatPresets.BubblesLook;

  private static bool Same(Color a, Color b) =>
    Mathf.Abs(a.r - b.r) < .004f && Mathf.Abs(a.g - b.g) < .004f && Mathf.Abs(a.b - b.b) < .004f;
}
