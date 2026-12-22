using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Overlay.Body;

/// <summary>
/// How tall one and two lines are in the row font, as layout measures them: for
/// badge alignment and the wrap limit. 0 until the first layout.
/// </summary>
internal sealed class ChatLineHeights
{
  // A line as tall as any the chat writes: Latin and Hangul, which may come from different fonts.
  private const string OneLineSample = "Ag가";
  private const string TwoLineSample = "Ag가\nAg가";

  public readonly State<float> One = new(0);
  public readonly State<float> Two = new(0);

  // Never drawn: layout places them, which measures them.
  public View Sizers() =>
    ZStack(
        Alignment.TopLeading,
        Text(OneLineSample).LineLimit(1).OnGeometryChange(frame => One.Value = frame.Height),
        Text(TwoLineSample).LineLimit(2).OnGeometryChange(frame => Two.Value = frame.Height)
      )
      .Hidden();
}
