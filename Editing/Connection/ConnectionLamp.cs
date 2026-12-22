using ElementChat.Chat;
using ElementChat.Overlay.Body;
using ElementKit;
using ElementUI;
using static ElementUI.UI;
using Color = UnityEngine.Color;

namespace ElementChat.Editing.Connection;

// The bar's lamp: the connection at a glance, breathing while something is on its way.
internal static class ConnectionLamp
{
  private static readonly UiColor LampOff = new Color(.36f, .36f, .36f, 1f);
  private static readonly UiColor LampBusy = new Color(.878f, .643f, .345f, 1f);
  private static readonly UiColor LampLive = new Color(1f, .306f, .271f, 1f);
  private static readonly UiColor LampBad = new Color(1f, .659f, .529f, 1f);
  private static readonly UiColor LampReplay = new Color(.42f, .66f, 1f, 1f);
  private static readonly UiColor HaloBusy = new Color(.878f, .643f, .345f, .16f);
  private static readonly UiColor HaloLive = new Color(1f, .306f, .271f, .18f);

  public static View Body(ConnectionStatus session)
  {
    Polled<ConnectionState> status = session.State;
    Polled<bool> active = session.Active;
    Polled<bool> playing = session.Playing;
    Timeline blink = Timeline.Periodic(.6f);
    return ZStack(
        Circle().Fill(() => Halo(status.Value, active.Value, playing.Value)).Frame(width: 18, height: 18),
        If(
          () => ConnectionRules.Lit(status.Value, active.Value, playing.Value),
          () => Circle().Fill(() => Ink(status.Value, playing.Value)).Frame(width: 10, height: 10),
          () => Circle().Stroke(LampOff, 1.5f).Frame(width: 10, height: 10)
        )
      )
      .Frame(width: 22, height: 22)
      // The timeline only runs while something reads it, so a steady lamp costs nothing.
      .Opacity(() => ConnectionRules.Busy(status.Value, active.Value, playing.Value) && !blink.Even ? .35f : 1f)
      .Animation(
        Motion.EaseInOut(.45f),
        value: () => ConnectionRules.Busy(status.Value, active.Value, playing.Value) && blink.Even
      )
      .OnDispose(blink.Dispose);
  }

  [Pure]
  private static UiColor Ink(ConnectionState status, bool playing) =>
    playing ? LampReplay
    : status == ConnectionState.Live ? LampLive
    : status
      is ConnectionState.Connecting
        or ConnectionState.Waiting
        or ConnectionState.Switching
        or ConnectionState.Retrying
      ? LampBusy
    : status == ConnectionState.Ended ? LampOff
    : LampBad;

  [Pure]
  private static UiColor Halo(ConnectionState status, bool active, bool playing) =>
    playing || !active ? ChatChrome.None
    : status == ConnectionState.Live ? HaloLive
    : status is ConnectionState.Connecting or ConnectionState.Switching or ConnectionState.Retrying ? HaloBusy
    : ChatChrome.None;
}
