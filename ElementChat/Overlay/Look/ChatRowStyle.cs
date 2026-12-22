using ElementChat.Chat;
using ElementChat.Overlay.Settings;
using ElementKit;
using UnityEngine;

namespace ElementChat.Overlay.Look;

/// <summary>
/// What a row shows by who wrote it and what players set: its name's color,
/// its badge, what it stands on and how clear it is. Each reads only what it is
/// given, so the body's expressions may call it (<c>[Pure]</c>).
/// </summary>
[ElementUI.Pure]
internal static class ChatRowStyle
{
  /// <summary>
  /// A name's color: a Super Chat's in the message color, so it is as clear as
  /// its words; the others by role when players color them, else as a viewer's.
  /// </summary>
  public static Color NameInk(int role, ChatSettings settings) =>
    role == ChatLine.Paid ? settings.TextColor
    : !settings.RoleColors ? Painting.Solid(settings.NameColor)
    : Painting.Solid(
      RolePaint(role, settings.NameColor, settings.MemberColor, settings.ModeratorColor, settings.OwnerColor)
    );

  /// <summary>The role whose badge a row shows: a member's, a moderator's or the owner's beside a shown name; 0 for none.</summary>
  public static int BadgeOf(int role, bool badges, bool named) =>
    badges && named && role >= ChatLine.Member && role <= ChatLine.Owner ? role : 0;

  /// <summary>The paint of a role's badge.</summary>
  public static Paint BadgePaint(int role, ChatSettings settings) =>
    RolePaint(role, settings.MemberColor, settings.MemberColor, settings.ModeratorColor, settings.OwnerColor);

  /// <summary>Whether a row stands on something: every row while backgrounds show, a Super Chat's while its plate does.</summary>
  public static bool Boxed(int role, bool background, bool paidPlate) =>
    background || (paidPlate && role == ChatLine.Paid);

  /// <summary>Whether a Super Chat's tint shows on the row.</summary>
  public static bool Tinted(int role, bool background, bool paidPlate) =>
    role == ChatLine.Paid && (background || paidPlate);

  /// <summary>
  /// How clear a row is while the top fades: the less of the element is left above its lower edge
  /// (<paramref name="below"/>), the fainter. Only a full element fades.
  /// </summary>
  public static float Opacity(bool fade, float below, float tall, float limit, float size) =>
    !fade || tall < limit - 1 ? 1 : Mathf.Lerp(.2f, 1, below / (ChatMeasures.Size(size) * 4));
  private static Paint RolePaint(int role, Paint other, Paint member, Paint moderator, Paint owner) =>
    role == ChatLine.Owner ? owner
    : role == ChatLine.Moderator ? moderator
    : role == ChatLine.Member ? member
    : other;
}
