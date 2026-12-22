using ElementKit;
using UnityEngine;

namespace ElementChat.Overlay.Settings;

/// <summary>
/// How rows are drawn, as one value: everything a look decides, and nothing
/// players keep across looks. A new one is made each time it is asked for, so
/// no two elements ever share a paint.
/// </summary>
/// <remarks>
/// Written in three parts, because an element saved before the Outline look
/// gets only two of them (<see cref="ChatMigration"/>): what that look added,
/// and the paints. The third part such an element saved itself.
/// </remarks>
internal sealed class ChatAppearance
{
  // What the Outline look added.
  public int Flow;
  public bool Colon,
    Badges;
  public float Outline;
  public Paint OutlineColor;
  public bool PaidPlate,
    FadeTop;

  // What elements saved before it kept through a save.
  public Color TextColor;
  public bool RoleColors,
    ShowBackground,
    Fill;
  public float Rounding,
    Spacing;

  // The paints, which those versions could not keep.
  public Paint NameColor,
    MemberColor,
    ModeratorColor,
    OwnerColor,
    PaidColor,
    Background,
    PaidBackground;

  /// <summary>How <paramref name="settings"/> draws, sharing its paints: give it settings nobody else holds.</summary>
  public static ChatAppearance Of(ChatSettings settings) =>
    new()
    {
      Flow = settings.Flow,
      Colon = settings.Colon,
      Badges = settings.Badges,
      Outline = settings.Outline,
      OutlineColor = settings.OutlineColor,
      PaidPlate = settings.PaidPlate,
      FadeTop = settings.FadeTop,
      TextColor = settings.TextColor,
      RoleColors = settings.RoleColors,
      ShowBackground = settings.ShowBackground,
      Fill = settings.Fill,
      Rounding = settings.Rounding,
      Spacing = settings.Spacing,
      NameColor = settings.NameColor,
      MemberColor = settings.MemberColor,
      ModeratorColor = settings.ModeratorColor,
      OwnerColor = settings.OwnerColor,
      PaidColor = settings.PaidColor,
      Background = settings.Background,
      PaidBackground = settings.PaidBackground,
    };

  public void ApplyTo(ChatSettings settings)
  {
    ApplyAdditions(settings);
    ApplySaved(settings);
    ApplyPaints(settings);
  }

  /// <summary>Only what the Outline look added.</summary>
  public void ApplyAdditions(ChatSettings settings)
  {
    settings.Flow = Flow;
    settings.Colon = Colon;
    settings.Badges = Badges;
    settings.Outline = Outline;
    settings.OutlineColor = OutlineColor;
    settings.PaidPlate = PaidPlate;
    settings.FadeTop = FadeTop;
  }

  public void ApplyPaints(ChatSettings settings)
  {
    settings.NameColor = NameColor;
    settings.MemberColor = MemberColor;
    settings.ModeratorColor = ModeratorColor;
    settings.OwnerColor = OwnerColor;
    settings.PaidColor = PaidColor;
    settings.Background = Background;
    settings.PaidBackground = PaidBackground;
  }

  private void ApplySaved(ChatSettings settings)
  {
    settings.TextColor = TextColor;
    settings.RoleColors = RoleColors;
    settings.ShowBackground = ShowBackground;
    settings.Fill = Fill;
    settings.Rounding = Rounding;
    settings.Spacing = Spacing;
  }
}
