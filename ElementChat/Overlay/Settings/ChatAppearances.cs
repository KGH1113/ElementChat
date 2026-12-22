using ElementKit;
using UnityEngine;

namespace ElementChat.Overlay.Settings;

/// <summary>
/// The five looks as data. <see cref="Outline"/> is a new element's look, the
/// defaults themselves. The other four are the looks from before it, with the
/// values they always had, so an element that used one draws as it did: each
/// says only where it differs from <see cref="Bubbles"/>.
/// </summary>
internal static class ChatAppearances
{
  /// <summary>The Light look's words, dark enough to read on its white rows.</summary>
  public static readonly Color LightText = new(.1f, .1f, .12f, 1f);

  public static ChatAppearance Outline() => ChatAppearance.Of(new ChatSettings());

  /// <summary>Dark see-through rows, warm white words, names by role beside their messages.</summary>
  public static ChatAppearance Bubbles() =>
    new()
    {
      // None of what the Outline look added: names beside their messages, no colon, badge or edge, no plate of a
      // Super Chat's own, every row as clear as the next.
      Flow = ChatFlow.Beside,
      Colon = false,
      Badges = false,
      Outline = 0,
      OutlineColor = Paint.Solid(Color.black),
      PaidPlate = false,
      FadeTop = false,

      TextColor = new Color(1f, .98f, .94f, 1f),
      RoleColors = true,
      ShowBackground = true,
      Fill = false,
      Rounding = 12,
      Spacing = 6,

      NameColor = Paint.Solid(new Color(1f, .98f, .94f, .62f)),
      MemberColor = Paint.Solid(new Color(.6f, .88f, .66f, 1f)),
      ModeratorColor = Paint.Solid(new Color(.62f, .76f, 1f, 1f)),
      OwnerColor = Paint.HighlightColor(),
      PaidColor = Paint.HighlightColor(),
      Background = Paint.Solid(new Color(0f, 0f, 0f, .5f)),
      PaidBackground = Paint.HighlightColor(.22f),
    };

  /// <summary>As Element's own texts: no background, the name in the highlight color, the message white.</summary>
  public static ChatAppearance TextOnly()
  {
    ChatAppearance look = Bubbles();
    look.ShowBackground = false;
    look.TextColor = Color.white;
    look.RoleColors = false;
    look.Spacing = 2;
    look.NameColor = Paint.HighlightColor();
    return look;
  }

  /// <summary>Light rows with dark words, for a dark game screen; colors deep enough to read on white.</summary>
  public static ChatAppearance Light()
  {
    ChatAppearance look = Bubbles();
    look.TextColor = LightText;
    look.NameColor = Paint.Solid(new Color(.1f, .1f, .12f, .6f));
    look.MemberColor = Paint.Solid(new Color(.08f, .47f, .22f, 1f));
    look.ModeratorColor = Paint.Solid(new Color(.16f, .33f, .82f, 1f));
    look.OwnerColor = Paint.Solid(new Color(.74f, .33f, .04f, 1f));
    look.PaidColor = Paint.Solid(new Color(.74f, .33f, .04f, 1f));
    look.Background = Paint.Solid(new Color(1f, 1f, 1f, .92f));
    look.PaidBackground = Paint.HighlightColor(.3f);
    return look;
  }

  /// <summary>One tidy column: every row as wide as the element, close together, with small corners.</summary>
  public static ChatAppearance List()
  {
    ChatAppearance look = Bubbles();
    look.Fill = true;
    look.Spacing = 2;
    look.Rounding = 4;
    look.Background = Paint.Solid(new Color(0f, 0f, 0f, .6f));
    return look;
  }
}
