using ElementChat.Chat;
using ElementChat.Overlay.Look;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Overlay.Body;

/// <summary>
/// What tells the roles apart without a letter of any alphabet: a member's
/// diamond, a moderator's tick, the owner's dot.
/// </summary>
internal static class ChatBadgeMark
{
  // White, whatever the badge's color.
  private static readonly UiColor Mark = UnityEngine.Color.white;

  public static View Body(ElementContext<ChatSettings> e, int role) =>
    role == ChatLine.Moderator
      ? Image(Icon.Check, 12).Foreground(Mark).ScaleEffect(() => ChatMeasures.BadgeScale(e.Settings.FontSize))
      : (role == ChatLine.Owner ? Circle() : Rectangle())
        .Fill(Mark)
        .Frame(
          width: () => ChatMeasures.BadgeMark(e.Settings.FontSize),
          height: () => ChatMeasures.BadgeMark(e.Settings.FontSize)
        )
        .RotationEffect(role == ChatLine.Member ? 45 : 0);
}
