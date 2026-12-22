using ElementChat.Overlay.Body;
using ElementChat.Session;
using ElementKit;

namespace ElementChat.Editing.Window;

// What the scenes show, read once a frame for the bar under them.
internal sealed class StageStatus
{
  private StageStatus() { }

  public Polled<bool> HasChat { get; private set; }
  public Polled<bool> SampleAsked { get; private set; }
  public Polled<bool> Arriving { get; private set; }
  public Polled<bool> Replaying { get; private set; }

  public static StageStatus Poll<T>(EditorViewModel<T> vm, ChatStage stage)
    where T : class, new() =>
    new()
    {
      HasChat = vm.Poll(() => CurrentChat.Session.Display.Length != 0),
      SampleAsked = vm.Poll(() => stage.Sample),
      Arriving = vm.Poll(() => stage.Playing),
      Replaying = vm.Poll(() => CurrentChat.Session.Playing),
    };
}
