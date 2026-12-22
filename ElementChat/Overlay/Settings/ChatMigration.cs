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
