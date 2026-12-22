using ElementChat.Chat;
using ElementUI;

namespace ElementChat.Editing.Connection;

// What the session's state means for the panel.
internal static class ConnectionRules
{
  [Pure]
  public static BarContent Shows(bool active, bool playing) =>
    playing ? BarContent.Replaying
    : active ? BarContent.Connected
    : BarContent.Field;

  // Whether the lamp is on at all: hollow while nothing is connected and nothing went wrong.
  [Pure]
  public static bool Lit(ConnectionState status, bool active, bool playing) =>
    playing || active || status != ConnectionState.Idle;

  // Whether the lamp breathes: something is on its way.
  [Pure]
  public static bool Busy(ConnectionState status, bool active, bool playing) =>
    !playing && active && status is ConnectionState.Connecting or ConnectionState.Switching or ConnectionState.Retrying;

  // Whether asking the channel again now could change anything.
  [Pure]
  public static bool CanCheck(ConnectionState status) =>
    status
      is ConnectionState.Waiting
        or ConnectionState.Live
        or ConnectionState.Switching
        or ConnectionState.Retrying
        or ConnectionState.NotFound
        or ConnectionState.NetworkError
        or ConnectionState.WebChanged
        or ConnectionState.Disabled;
}
