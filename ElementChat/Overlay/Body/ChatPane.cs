using ElementChat.Overlay.Look;
using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Overlay.Body;

/// <summary>
/// The window the messages stand in: the newest at its bottom, and what no longer fits cut off at its top. It is as
/// tall as players set, or grows with the messages up to that.
/// </summary>
internal sealed class ChatPane
{
  private readonly ElementContext<ChatSettings> _element;
  private readonly State<Frame> _frame = new(default);

  public ChatPane(ElementContext<ChatSettings> element) => _element = element;

  // head: how much of the element's height is taken above it.
  public View Body(View rows, State<float> head, bool right)
  {
    Alignment bottom = right ? Alignment.BottomTrailing : Alignment.BottomLeading;
    return ZStack(bottom, rows.Padding(() => Around(Room(_element.Settings.FontSize))).FixedSize(false, true))
      .Frame(
        height: () =>
          _element.Settings.FixedHeight ? Tall(_element.Settings, head.Value) + Room(_element.Settings.FontSize) : float.NaN,
        maxHeight: () => Tall(_element.Settings, head.Value) + Room(_element.Settings.FontSize),
        alignment: bottom
      )
      .OnGeometryChange(frame => _frame.Value = frame)
      .ClipShape(Rectangle())
      .Padding(() => Around(-Room(_element.Settings.FontSize)));
  }

  // A row that fades as it nears the top.
  public View Fading(View row, State<float> head)
  {
    State<float> bottom = new(0);
    return row.Opacity(() =>
        ChatRowStyle.Opacity(
          _element.Settings.FadeTop,
          bottom.Value - _frame.Value.Y,
          _frame.Value.Height - Room(_element.Settings.FontSize),
          Tall(_element.Settings, head.Value),
          _element.Settings.FontSize
        )
      )
      .OnGeometryChange(frame => bottom.Value = frame.Y + frame.Height);
  }

  // Not above, where messages are cut off.
  [ElementUI.Pure]
  private static Insets Around(float room) => new(0, room, room, room);

  [ElementUI.Pure]
  private static float Room(float size) => ChatMeasures.CutRoom(size);

  [ElementUI.Pure]
  private static float Tall(ChatSettings settings, float head) =>
    UnityEngine.Mathf.Max(1, ChatMeasures.Height(settings.Height) - head);
}
