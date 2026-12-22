using System;
using ElementKit;
using ElementUI;
using static ElementUI.UI;
using Color = UnityEngine.Color;

namespace ElementChat.Overlay.Body;

/// <summary>
/// What the chat's editing screen is drawn with beside Element's own parts:
/// the colors of its chat window and the few controls that stand on the
/// window's bars. They take Element's accent from the theme, so they follow
/// the highlight color players picked, and they are opaque, so they read the
/// same over the window's dark and bright scenes.
/// </summary>
internal static class ChatChrome
{
  /// <summary>The window's corners.</summary>
  public const float Corner = 14;

  /// <summary>The window's top bar, where the stream is, and its bottom bar.</summary>
  public const float BarHeight = 52,
    FootHeight = 48;

  /// <summary>The window's bars.</summary>
  public static readonly Color Bar = new(.078f, .078f, .078f, 1f);

  /// <summary>Sunk into a bar: the link field, the Sample | Live switch.</summary>
  public static readonly Color Well = new(.039f, .039f, .039f, 1f);

  /// <summary>The thin edge around the window and what is sunk into its bars.</summary>
  public static readonly Color Hair = new(1f, 1f, 1f, .07f);

  /// <summary>A look's tile: a property row's fill in Element's editors, so it sits on the screen as one of them.</summary>
  public static readonly Color Tile = new(.074f, .074f, .074f, 1f);

  /// <summary>Behind a look's small preview: between the two scenes, so dark rows and light rows both show.</summary>
  public static readonly Color Slate = new(.149f, .165f, .2f, 1f);

  /// <summary>The window's two scenes: a dark game screen and a bright one.</summary>
  public static readonly Color Night = new(.078f, .09f, .114f, 1f),
    Day = new(.906f, .922f, .945f, 1f);

  /// <summary>A small round button on a bar.</summary>
  public static readonly Color Raised = new(.137f, .137f, .137f, 1f);

  /// <summary>Nothing: a ring that isn't drawn, a segment that isn't picked.</summary>
  public static readonly UiColor None = new Color(0f, 0f, 0f, 0f);

  private static readonly UiColor TrackOff = new Color(.44f, .44f, .46f, 1f);
  private static readonly UiColor KnobOff = new Color(.96f, .96f, .96f, 1f);
  private static readonly UiColor MiniFill = new Color(1f, 1f, 1f, .09f);

  /// <summary>
  /// A button on one of the window's bars: Element's own button, or its main
  /// action with <see cref="ButtonStyle.Prominent"/>, with a bar's smaller words.
  /// </summary>
  public static View BarButton(string label, Action action, ButtonStyle style = ButtonStyle.Standard) =>
    Button(Text(label).Font(Font.Caption.Sized(13)).LineLimit(1), action, style).Frame(height: 34);

  /// <summary>Dismiss a message under the source bar.</summary>
  public static View MiniClose(Action action) =>
    Button(Image(Icon.Close, 12).Frame(width: 24, height: 24), action, ButtonStyle.Plain)
      .ButtonStyle(new ButtonSurfaceStyle(MiniFill, 7));

  /// <summary>
  /// Element's switch as its property rows draw it: a track with a knob at its
  /// on or off end. It only shows <paramref name="on"/>; the row around it takes the click.
  /// </summary>
  public static View Knob(Polled<bool> on) =>
    ZStack(
        Alignment.Leading,
        Capsule().Fill(() => on.Value ? Colors.Surface : TrackOff).Frame(width: 30, height: 18),
        // On, the track is the surface tinted with the accent, as Element's main buttons are.
        Capsule().Fill(Colors.Accent).Frame(width: 30, height: 18).Opacity(() => on.Value ? .13f : 0f),
        Circle()
          .Fill(() => on.Value ? Colors.Accent : KnobOff)
          .Frame(width: 10, height: 10)
          .Offset(x: () => on.Value ? 16f : 4f)
      )
      .Frame(width: 30, height: 18)
      .Animation(Motion.EaseOut(.16f), value: () => on.Value)
      .AllowsHitTesting(false);

  /// <summary>
  /// A play mark: the right half of a square stood on its corner, since a
  /// triangle is no shape of its own.
  /// </summary>
  public static View PlayMark() =>
    Rectangle()
      .Fill(Colors.Foreground)
      .Frame(width: 10, height: 10)
      .RotationEffect(45)
      .Offset(x: -3.5f)
      .Frame(width: 7, height: 14)
      .ClipShape(Rectangle())
      // The eye centers a triangle on its weight, a little right of its box.
      .Offset(x: 1.5f);

  /// <summary>A stop mark.</summary>
  public static View StopMark() => RoundedRectangle(2.5f).Fill(Colors.Foreground).Frame(width: 10, height: 10);
}
