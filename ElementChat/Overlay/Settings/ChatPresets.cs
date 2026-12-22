using System.Reflection;
using ElementChat.Overlay.Look;
using UnityEngine;

namespace ElementChat.Overlay.Settings;

/// <summary>
/// What one click changes on a chat element: a look, the way back to the
/// defaults, and what the editing screen's other previews are told to show.
/// A look changes how rows are drawn (colors, edge, what rows stand on,
/// corners, gaps, where names stand and whether rows fill the width) and
/// leaves the rest as players set it: where the element is, its width and
/// height, its font and size. What each look is, is in <see cref="ChatAppearances"/>.
/// </summary>
internal static class ChatPresets
{
  /// <summary>What <see cref="ChatSettings.Look"/> holds after each look.</summary>
  public const int OutlineLook = 0,
    BubblesLook = 1,
    TextOnlyLook = 2,
    LightLook = 3,
    ListLook = 4;

  private static readonly FieldInfo[] Fields = typeof(ChatSettings).GetFields(
    BindingFlags.Instance | BindingFlags.Public
  );

  // A small preview's width in text sizes. Allow for the amount, both gaps and bubble padding at small sizes.
  private const float ThumbnailEms = 13.5f;

  public static void Outline(ChatSettings settings) => Put(settings, ChatAppearances.Outline(), OutlineLook);

  public static void Bubbles(ChatSettings settings) => Put(settings, ChatAppearances.Bubbles(), BubblesLook);

  public static void TextOnly(ChatSettings settings) => Put(settings, ChatAppearances.TextOnly(), TextOnlyLook);

  public static void Light(ChatSettings settings) => Put(settings, ChatAppearances.Light(), LightLook);

  public static void List(ChatSettings settings) => Put(settings, ChatAppearances.List(), ListLook);

  /// <summary>
  /// For a look's small preview only: the three specimen messages on one line
  /// each, in an element just wide enough for them, so the look reads at that
  /// size and no row is cut. The width follows the text size, so it holds as
  /// many letters whatever size players set. Never applied to an element.
  /// </summary>
  public static void Thumbnail(ChatSettings settings)
  {
    settings.Height = 2400;
    settings.FixedHeight = false;
    settings.Width = Mathf.Round(ChatMeasures.Size(settings.FontSize) * ThumbnailEms);
    settings.Align = 0;
    settings.Lines = 1;
    settings.LimitLines = true;
    settings.HideOld = false;
    settings.FadeTop = false;
    settings.Sample = ChatSampleMode.Specimen;
  }

  /// <summary>For the editing screen's second scene only: the same element, showing what the first scene shows.</summary>
  public static void Mirror(ChatSettings settings) => settings.Sample = ChatSampleMode.Mirror;

  /// <summary>Everything back to how a new chat element starts.</summary>
  public static void Reset(ChatSettings settings)
  {
    ChatSettings fresh = new();
    foreach (FieldInfo field in Fields)
      field.SetValue(settings, field.GetValue(fresh));
  }

  private static void Put(ChatSettings settings, ChatAppearance appearance, int look)
  {
    appearance.ApplyTo(settings);
    settings.Look = look;
  }
}
