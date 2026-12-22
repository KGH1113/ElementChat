using ElementUI;

namespace ElementChat.Editing.Connection;

// A field's refusal: a step right, a step left, and back.
internal sealed class FieldShake
{
  public State<float> Offset { get; } = new(0);

  public void Shake()
  {
    Offset.Value = 6;
    Runtime.Delay(.07f, () => Offset.Value = -4);
    Runtime.Delay(.14f, () => Offset.Value = 0);
  }
}
