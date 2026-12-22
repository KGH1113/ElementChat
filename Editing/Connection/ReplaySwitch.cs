using ElementChat.Overlay.Body;
using ElementChat.Session;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Editing.Connection;

// The switch on the window's bottom bar: whether new messages are saved in TUFReplay's replays,
// with the viewers' names. It says so itself, since a shared replay shows them.
internal static class ReplaySwitch
{
  public static View Body<T>(EditorViewModel<T> vm)
    where T : class, new()
  {
    var text = new ConnectionText(vm.L);
    Polled<bool> ready = vm.Poll(() => CurrentChat.Session.ReplayAvailable);
    Polled<bool> saves = vm.Poll(() => CurrentChat.Session.ReplayAvailable && CurrentChat.Session.Record);
    Polled<bool> full = vm.Poll(() => CurrentChat.Session.LimitReached);
    Polled<bool> playing = vm.Poll(() => CurrentChat.Session.Playing);
    return Button(
        HStack(
          10,
          Text(() => text.Saving(ready.Value, full.Value))
            .Font(Font.Caption.Sized(12.5f))
            .Foreground(() => ready.Value && !playing.Value ? Colors.Foreground : Colors.Muted)
            .LineLimit(1),
          ChatChrome.Knob(saves).Opacity(() => ready.Value && !playing.Value ? 1f : .4f)
        ),
        () => CurrentChat.Session.Record = !CurrentChat.Session.Record,
        ButtonStyle.Plain
      )
      .Disabled(() => !ready.Value || playing.Value)
      .Hint(() => text.SavingHint(ready.Value, saves.Value, full.Value));
  }
}
