using ElementChat.Chat;
using ElementChat.Overlay.Body;
using ElementChat.Session;
using ElementKit;
using ElementUI;
using static ElementUI.UI;
using Color = UnityEngine.Color;

namespace ElementChat.Editing.Connection;

// One line, only while something needs the player: what happened and what to do, with the one action that helps.
internal static class ProblemLine
{
  private static readonly UiColor WarmFill = new Color(.165f, .11f, .082f, 1f);
  private static readonly UiColor WarmInk = new Color(1f, .722f, .612f, 1f);
  private static readonly UiColor CalmFill = new Color(.098f, .106f, .125f, 1f);
  private static readonly UiColor CalmInk = new Color(.788f, .808f, .839f, 1f);

  public static View Body(ConnectionStatus session, ConnectionText text)
  {
    Polled<ConnectionState> status = session.State;
    Polled<bool> active = session.Active;
    Polled<bool> playing = session.Playing;
    Polled<bool> channel = session.IsChannel;
    Polled<int> retrySeconds = session.RetrySeconds;
    return If(
      () => !playing.Value && text.Problem(status.Value, channel.Value, retrySeconds.Value).Length != 0,
      () =>
        HStack(
            10,
            Text(() => text.Problem(status.Value, channel.Value, retrySeconds.Value))
              .Font(Font.Caption.Sized(12.5f))
              .Foreground(() => status.Value == ConnectionState.Ended ? CalmInk : WarmInk)
              .LineLimit(1)
              .Frame(maxWidth: float.PositiveInfinity, alignment: Alignment.Leading),
            If(() => !active.Value, () => ChatChrome.MiniClose(CurrentChat.Session.Disconnect))
          )
          .Padding(new Insets(0, 38, 0, 9))
          .Frame(maxWidth: float.PositiveInfinity, height: 34)
          .Background(Rectangle().Fill(() => status.Value == ConnectionState.Ended ? CalmFill : WarmFill))
    );
  }
}
