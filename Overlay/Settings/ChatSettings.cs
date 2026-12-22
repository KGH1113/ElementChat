using System;
using ElementChat.Overlay.Look;
using ElementKit;
using UnityEngine;

namespace ElementChat.Overlay.Settings;

/// <summary>
/// What players change on the chat element. Element saves it with the layout
/// and profiles, so nothing here names a stream. The connection
/// is the session's (<see cref="ConnectionPanel"/>). The field initializers are
/// the defaults, the Outline look (<see cref="ChatPresets.Outline"/>): no
/// background, white words with a dark edge, a name, a colon and its message
/// as one run, a small badge for each role.
/// </summary>
/// <remarks>
/// An element saved before the Outline look has none of the fields that look
/// added, and would pick up their new defaults. <see cref="Loaded"/> tells it
/// apart by <see cref="Format"/> and gives those fields the values that draw it
/// as it was. The other half of this class keeps the paints through a save
/// (ChatPalette.cs).
/// </remarks>
[Serializable]
public sealed partial class ChatSettings
{
  /// <summary>What <see cref="Format"/> is in an element this version saved.</summary>
  internal const int CurrentFormat = 1;

  // ---- Messages ----

  /// <summary>How many messages show at once, the newest at the bottom: 1 to <see cref="ChatLine.Capacity"/>.</summary>
  public int Rows = 6;

  /// <summary>A long message wraps onto a second line; off, every message keeps to one line.</summary>
  public bool TwoLines = true;

  /// <summary>Off, messages stay until newer ones push them out, so a replay shows what was on screen.</summary>
  public bool HideOld;

  /// <summary>With <see cref="HideOld"/>, how long a message shows.</summary>
  public float HideAfterSeconds = 30;

  /// <summary>The two rows at the top of a full element are fainter, the topmost the most.</summary>
  public bool FadeTop = true;

  // ---- Layout ----

  /// <summary>The element's width; a row is never wider.</summary>
  public float Width = 460;

  /// <summary>Between two rows.</summary>
  public float Spacing = 4;

  /// <summary>The side the rows sit on: 0 left, 1 right.</summary>
  public int Align;

  /// <summary>Every row as wide as the element, rather than as wide as its words.</summary>
  public bool Fill;

  // ---- Text ----

  /// <summary>A font of the overlay's; empty is the one players picked for the overlay.</summary>
  public string Font = "";

  public float FontSize = 20;

  /// <summary>The message.</summary>
  public Color TextColor = Color.white;

  /// <summary>The edge around every word, in percent of the text size: 0 for none, <see cref="ChatLook.OutlineMax"/> at most.</summary>
  public float Outline = ChatLook.OutlineMax;

  public Paint OutlineColor = Paint.Solid(Color.black);

  // ---- Names ----

  public bool ShowNames = true;

  /// <summary>
  /// Where a name stands: <see cref="ChatLook.Inline"/>, in one run with its
  /// message, which wraps under it; <see cref="ChatLook.Beside"/>, in a column
  /// of its own beside the message.
  /// </summary>
  public int Flow = ChatLook.Inline;

  /// <summary>A colon after each name.</summary>
  public bool Colon = true;

  /// <summary>A small badge in the role's color before a member's, a moderator's and the owner's name.</summary>
  public bool Badges = true;

  /// <summary>A viewer's name, and every name while <see cref="RoleColors"/> is off.</summary>
  public Paint NameColor = Paint.Solid(new Color(.824f, .839f, .863f, 1f));

  // ---- Roles ----

  /// <summary>Members, moderators and the channel owner each in their own name color.</summary>
  public bool RoleColors = true;

  /// <summary>A member's badge, and name while <see cref="RoleColors"/> is on.</summary>
  public Paint MemberColor = Paint.Solid(new Color(.36f, .84f, .55f, 1f));

  public Paint ModeratorColor = Paint.Solid(new Color(.42f, .66f, 1f, 1f));

  public Paint OwnerColor = Paint.HighlightColor();

  // ---- Background ----

  public bool ShowBackground;

  /// <summary>Behind every row.</summary>
  public Paint Background = Paint.Solid(new Color(0f, 0f, 0f, .5f));

  public float Rounding = 8;

  // ---- Super Chats ----

  /// <summary>A Super Chat's row keeps its tint while <see cref="ShowBackground"/> is off.</summary>
  public bool PaidPlate = true;

  /// <summary>Over a Super Chat's row, on top of <see cref="Background"/>.</summary>
  public Paint PaidBackground = Paint.HighlightColor(.9f);

  /// <summary>A Super Chat's amount.</summary>
  public Paint PaidColor = Paint.Solid(new Color(1f, .945f, .788f, 1f));

  // ---- What Element keeps for the editing screen ----

  /// <summary>The look picked last (<see cref="ChatPresets"/>): the editing screen marks it.</summary>
  public int Look;

  /// <summary>
  /// Always 0 in a placed element. The editing screen's other previews set it in
  /// their copy of the settings: <see cref="ChatLook.Specimen"/> for a look's
  /// small preview, <see cref="ChatLook.Mirror"/> for the second scene.
  /// </summary>
  public int Sample;

  /// <summary>Which version saved the element: 0 before the Outline look, then <see cref="CurrentFormat"/>.</summary>
  public int Format;

  /// <summary>Before the settings are saved or copied: they are this version's.</summary>
  internal void Saving() => Format = CurrentFormat;

  /// <summary>
  /// After saved settings were read over fresh defaults, paints included. An
  /// element from before the Outline look keeps the look it had.
  /// </summary>
  internal void Loaded()
  {
    if (Format >= CurrentFormat)
      return;
    ChatPresets.Restore(this);
    Format = CurrentFormat;
  }
}
