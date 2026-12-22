using System.Reflection;
using ElementChat.Overlay.Look;
using ElementKit;
using UnityEngine;

namespace ElementChat.Overlay.Settings;

/// <summary>
/// The looks players pick with one click, and the way back to the defaults.
/// A look changes how rows are drawn (colors, edge, what rows stand on,
/// corners, gaps, where names stand and whether rows fill the width) and
/// leaves the rest as players set it: where the element is, its width and
/// rows, its font and size. Each writes paints of its own, so no two elements
/// ever share one.
/// </summary>
/// <remarks>
/// <see cref="Outline"/> is a new element's look. The other four are the looks
/// from before it, with the values they always had, so an element that used
/// one draws as it did.
/// </remarks>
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

  // The Light look's words, dark enough to read on its white rows.
  private static readonly Color LightText = new(.1f, .1f, .12f, 1f);

  // A small preview's width in text sizes. Allow for the amount, both gaps and bubble padding at small sizes.
  private const float ThumbnailEms = 13.5f;

  /// <summary>
  /// The defaults: nothing behind the rows, white words with a dark edge, a
  /// badge, the name, a colon and the message as one run, a plate in the
  /// highlight color under Super Chats, the top of a full element fading.
  /// </summary>
  public static void Outline(ChatSettings settings)
  {
    ChatSettings look = new();
    settings.TextColor = look.TextColor;
    settings.Outline = look.Outline;
    settings.OutlineColor = look.OutlineColor;
    settings.Flow = look.Flow;
    settings.Colon = look.Colon;
    settings.Badges = look.Badges;
    settings.NameColor = look.NameColor;
    settings.RoleColors = look.RoleColors;
    settings.MemberColor = look.MemberColor;
    settings.ModeratorColor = look.ModeratorColor;
    settings.OwnerColor = look.OwnerColor;
    settings.ShowBackground = look.ShowBackground;
    settings.Background = look.Background;
    settings.Rounding = look.Rounding;
    settings.PaidPlate = look.PaidPlate;
    settings.PaidBackground = look.PaidBackground;
    settings.PaidColor = look.PaidColor;
    settings.Spacing = look.Spacing;
    settings.Fill = look.Fill;
    settings.FadeTop = look.FadeTop;
    settings.Look = OutlineLook;
  }

  /// <summary>Dark see-through rows, warm white words, names by role beside their messages.</summary>
  public static void Bubbles(ChatSettings settings)
  {
    Classic(settings);
    Paints(settings, BubblesLook);
    settings.Look = BubblesLook;
  }

  /// <summary>As Element's own texts: no background, the name in the highlight color, the message white.</summary>
  public static void TextOnly(ChatSettings settings)
  {
    Classic(settings);
    settings.ShowBackground = false;
    settings.TextColor = Color.white;
    settings.RoleColors = false;
    settings.Spacing = 2;
    Paints(settings, TextOnlyLook);
    settings.Look = TextOnlyLook;
  }

  /// <summary>Light rows with dark words, for a dark game screen; colors deep enough to read on white.</summary>
  public static void Light(ChatSettings settings)
  {
    Classic(settings);
    settings.TextColor = LightText;
    Paints(settings, LightLook);
    settings.Look = LightLook;
  }

  /// <summary>One tidy column: every row as wide as the element, close together, with small corners.</summary>
  public static void List(ChatSettings settings)
  {
    Classic(settings);
    settings.Fill = true;
    settings.Spacing = 2;
    settings.Rounding = 4;
    Paints(settings, ListLook);
    settings.Look = ListLook;
  }

  /// <summary>
  /// For a look's small preview only: the three specimen messages on one line
  /// each, in an element just wide enough for them, so the look reads at that
  /// size and no row is cut. The width follows the text size, so it holds as
  /// many letters whatever size players set. Never applied to an element.
  /// </summary>
  public static void Thumbnail(ChatSettings settings)
  {
    settings.Rows = 3;
    settings.Width = Mathf.Round(ChatLook.Size(settings.FontSize) * ThumbnailEms);
    settings.Align = 0;
    settings.TwoLines = false;
    settings.HideOld = false;
    settings.FadeTop = false;
    settings.Sample = ChatLook.Specimen;
  }

  /// <summary>For the editing screen's second scene only: the same element, showing what the first scene shows.</summary>
  public static void Mirror(ChatSettings settings) => settings.Sample = ChatLook.Mirror;

  /// <summary>Everything back to how a new chat element starts.</summary>
  public static void Reset(ChatSettings settings)
  {
    ChatSettings fresh = new();
    foreach (FieldInfo field in Fields)
      field.SetValue(settings, field.GetValue(fresh));
  }

  /// <summary>
  /// For an element saved before the Outline look (<see cref="ChatSettings.Loaded"/>):
  /// the fields it never saved get the values that draw it as it was. Those
  /// are the fields the Outline look added and the paints, which that version
  /// could not keep through a save; they come from the look its saved numbers
  /// and switches belong to.
  /// </summary>
  public static void Restore(ChatSettings settings)
  {
    int look =
      !settings.ShowBackground && !settings.RoleColors && Same(settings.TextColor, Color.white) ? TextOnlyLook
      : Same(settings.TextColor, LightText) ? LightLook
      : settings.Fill && settings.Rounding == 4 && settings.Spacing == 2 ? ListLook
      : BubblesLook;
    Plain(settings);
    Paints(settings, look);
    settings.Look = look;
    settings.Sample = 0;
  }

  // What the four looks from before the Outline look share, as Bubbles has it.
  private static void Classic(ChatSettings settings)
  {
    Plain(settings);
    settings.TextColor = new Color(1f, .98f, .94f, 1f);
    settings.RoleColors = true;
    settings.ShowBackground = true;
    settings.Rounding = 12;
    settings.Spacing = 6;
    settings.Fill = false;
  }

  // None of what the Outline look added: names beside their messages, no colon, badge or edge, no plate of a
  // Super Chat's own, every row as clear as the next.
  private static void Plain(ChatSettings settings)
  {
    settings.Flow = ChatLook.Beside;
    settings.Colon = false;
    settings.Badges = false;
    settings.Outline = 0;
    settings.OutlineColor = Paint.Solid(Color.black);
    settings.PaidPlate = false;
    settings.FadeTop = false;
  }

  // The paints of one of the four looks from before the Outline look.
  private static void Paints(ChatSettings settings, int look)
  {
    bool light = look == LightLook;
    settings.NameColor =
      look == TextOnlyLook
        ? Paint.HighlightColor()
        : Paint.Solid(light ? new Color(.1f, .1f, .12f, .6f) : new Color(1f, .98f, .94f, .62f));
    settings.MemberColor = Paint.Solid(light ? new Color(.08f, .47f, .22f, 1f) : new Color(.6f, .88f, .66f, 1f));
    settings.ModeratorColor = Paint.Solid(light ? new Color(.16f, .33f, .82f, 1f) : new Color(.62f, .76f, 1f, 1f));
    settings.OwnerColor = light ? Paint.Solid(new Color(.74f, .33f, .04f, 1f)) : Paint.HighlightColor();
    settings.PaidColor = light ? Paint.Solid(new Color(.74f, .33f, .04f, 1f)) : Paint.HighlightColor();
    settings.Background = Paint.Solid(
      light ? new Color(1f, 1f, 1f, .92f) : new Color(0f, 0f, 0f, look == ListLook ? .6f : .5f)
    );
    settings.PaidBackground = Paint.HighlightColor(light ? .3f : .22f);
  }

  private static bool Same(Color a, Color b) =>
    Mathf.Abs(a.r - b.r) < .004f && Mathf.Abs(a.g - b.g) < .004f && Mathf.Abs(a.b - b.b) < .004f;
}
