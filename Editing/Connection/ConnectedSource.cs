using ElementChat.Chat;
using ElementChat.Overlay.Body;
using ElementKit;
using ElementUI;
using static ElementUI.UI;
using Color = UnityEngine.Color;

namespace ElementChat.Editing.Connection;

// The bar while a source is connected: its name, what it is doing, Check now and Disconnect.
internal static class ConnectedSource
{
  private static readonly UiColor LiveTag = new Color(.898f, .204f, .169f, 1f);
  private static readonly UiColor OnLiveTag = new Color(1f, 1f, 1f, 1f);

  public static View Body(ConnectionStatus session, ConnectionCommands commands, ConnectionText text)
  {
    Polled<string> source = session.Source;
    Polled<string> video = session.Video;
    Polled<ConnectionState> status = session.State;
    Polled<bool> chat = session.HasChat;
    Polled<bool> canRetry = session.CanRetry;
    Polled<bool> channel = session.IsChannel;
    return HStack(
      8,
      HStack(
          9,
          Text(() => source.Value).Font(Font.Caption.Sized(14)).LineLimit(1).Hint(() => source.Value),
          If(
            () => status.Value == ConnectionState.Live,
            () =>
              Text("LIVE")
                .Font(Font.Caption.Sized(10.5f))
                .Foreground(OnLiveTag)
                .LineLimit(1)
                .Padding(new Insets(2, 6))
                .Background(RoundedRectangle(4).Fill(LiveTag))
                .Hint(() => video.Value)
                .LayoutPriority(1)
          ),
          Text(() => text.Doing(status.Value, video.Value.Length != 0, chat.Value))
            .Font(Font.Caption.Sized(13))
            .Foreground(Colors.Muted)
            .LineLimit(1)
            .LayoutPriority(1)
        )
        .Frame(maxWidth: float.PositiveInfinity, alignment: Alignment.Leading),
      // The previous room can stay open after a restart.
      If(
        () => canRetry.Value && ConnectionRules.CanCheck(status.Value),
        () => ChatChrome.BarButton(text.CheckNow, commands.CheckNow).Hint(() => text.CheckNowHint())
      ),
      ChatChrome.BarButton(text.Disconnect, commands.Disconnect).Hint(() => text.DisconnectHint(channel.Value))
    );
  }
}
