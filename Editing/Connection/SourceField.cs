using ElementChat.Overlay.Body;
using ElementUI;
using static ElementUI.UI;
using Color = UnityEngine.Color;
using GUIUtility = UnityEngine.GUIUtility;

namespace ElementChat.Editing.Connection;

// The bar while nothing is connected: the field, what it holds, Paste and Connect.
internal static class SourceField
{
  private static readonly UiColor Refused = new Color(1f, .659f, .529f, 1f);
  private static readonly UiColor EdgeAtRest = ChatChrome.Hair;

  public static View Body(ConnectionForm form, FieldShake shake, ConnectionCommands commands, ConnectionText text)
  {
    State<InputKind> holds = form.Holds;
    State<float> nudge = shake.Offset;
    return HStack(
      8,
      HStack(
          8,
          TextField(form.Input.ToBinding(), text.FieldPlaceholder)
            .TextFieldStyle(TextFieldStyle.Plain)
            .CharacterLimit(2048)
            .OnTextChanged(form.Type)
            .OnSubmit(_ => commands.Connect())
            .Font(Font.Caption.Sized(13))
            .Frame(maxWidth: float.PositiveInfinity),
          If(() => holds.Value != InputKind.Nothing, () => Chip(holds, text))
        )
        .Padding(new Insets(0, 12, 0, 6))
        .Frame(maxWidth: float.PositiveInfinity, height: 34)
        .Background(RoundedRectangle(8).Fill(ChatChrome.Well))
        .Overlay(RoundedRectangle(8).Stroke(() => nudge.Value != 0 ? Refused : EdgeAtRest, 1).AllowsHitTesting(false))
        .Offset(x: () => nudge.Value)
        .Animation(Motion.EaseOut(.06f), value: () => nudge.Value),
      ChatChrome.BarButton(text.Paste, () => commands.Paste(GUIUtility.systemCopyBuffer)),
      ChatChrome
        .BarButton(text.Connect, commands.Connect, ButtonStyle.Prominent)
        .Disabled(() => holds.Value <= InputKind.Nothing)
    );
  }

  // Says what the field holds, so the player knows what Connect will do before pressing it.
  private static View Chip(State<InputKind> holds, ConnectionText text) =>
    Text(() => text.Holds(holds.Value))
      .Font(Font.Caption.Sized(11.5f))
      .LineLimit(1)
      .Foreground(() => holds.Value < InputKind.Nothing ? Colors.Muted : Colors.Accent)
      .LayoutPriority(1)
      .Padding(new Insets(0, 9))
      .Frame(height: 22)
      .Background(Capsule().Fill(() => holds.Value < InputKind.Nothing ? Colors.Muted : Colors.Accent).Opacity(.18f));
}
