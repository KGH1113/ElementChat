using ElementChat.Editing.Connection;
using ElementChat.Overlay.Body;
using ElementChat.Session;
using ElementKit;
using ElementUI;
using static ElementUI.UI;

namespace ElementChat.Editing;

/// <summary>
/// Where the chat comes from, as the top bar of the editing screen's chat
/// window: a lamp, then a field for a channel or a stream link while nothing
/// is connected, or the connected source with what it is doing; and, only
/// when something needs the player, one line under it that says what happened
/// and what to do.
/// </summary>
/// <remarks>
/// <para>
/// A channel is remembered: its chat connects whenever it goes live, in this
/// game session and the next, until the player disconnects it. A stream link
/// connects that one stream. The field says which of the two it holds before
/// the player connects, and Connect stays off until it holds one.
/// </para>
/// <para>
/// Session controls are deliberately outside <c>ChatSettings</c>: neither the
/// clipboard nor the field is part of Element's undo history, its looks or its
/// profile exports, and connecting or recording applies to every chat element
/// at once.
/// </para>
/// </remarks>
internal static class ConnectionPanel
{
  public static View Body<T>(EditorViewModel<T> vm)
    where T : class, new()
  {
    var text = new ConnectionText(vm.L);
    // After a stream that could not be joined, its link is back in the field to mend or try again.
    var form = new ConnectionForm(CurrentChat.Session.Source);
    var shake = new FieldShake();
    var commands = new ConnectionCommands(form, text, vm.Notice, shake.Shake);
    var session = ConnectionStatus.Poll(vm);
    Polled<bool> active = session.Active;
    Polled<bool> playing = session.Playing;

    View Replaying() =>
      Text(text.ReplayChat)
        .Font(Font.Caption.Sized(13))
        .Foreground(Colors.Muted)
        .LineLimit(1)
        .Frame(maxWidth: float.PositiveInfinity, alignment: Alignment.Leading);

    View bar = HStack(
        8,
        ConnectionLamp.Body(session),
        Switch(
            () => ConnectionRules.Shows(active.Value, playing.Value),
            shows =>
              shows == BarContent.Field ? SourceField.Body(form, shake, commands, text)
              : shows == BarContent.Connected ? ConnectedSource.Body(session, commands, text)
              : Replaying()
          )
          .Frame(maxWidth: float.PositiveInfinity)
      )
      .Padding(new Insets(0, 14, 0, 9))
      .Frame(maxWidth: float.PositiveInfinity, height: ChatChrome.BarHeight);

    // Drawn the same wherever it stands, a property column included.
    return VStack(0, bar, ProblemLine.Body(session, text)).ControlStyle(null);
  }
}
