using ElementChat.Chat;
using ElementChat.Session;
using ElementKit;

namespace ElementChat.Editing.Connection;

// What the session says, read once a frame while the panel shows.
internal sealed class ConnectionStatus
{
  private ConnectionStatus() { }

  public Polled<bool> Active { get; private set; }
  public Polled<bool> IsChannel { get; private set; }
  public Polled<string> Video { get; private set; }
  public Polled<int> RetrySeconds { get; private set; }
  public Polled<bool> CanRetry { get; private set; }
  public Polled<string> Source { get; private set; }
  public Polled<ConnectionState> State { get; private set; }
  public Polled<bool> Playing { get; private set; }
  public Polled<bool> HasChat { get; private set; }

  public static ConnectionStatus Poll<T>(EditorViewModel<T> vm)
    where T : class, new() =>
    new()
    {
      Active = vm.Poll(() => CurrentChat.Session.Active),
      IsChannel = vm.Poll(() => CurrentChat.Session.IsChannel),
      Video = vm.Poll(() => CurrentChat.Session.Video),
      RetrySeconds = vm.Poll(() => CurrentChat.Session.RetrySeconds),
      CanRetry = vm.Poll(() => CurrentChat.Session.CanRetry),
      Source = vm.Poll(() => CurrentChat.Session.Source),
      State = vm.Poll(() => CurrentChat.Session.Status),
      Playing = vm.Poll(() => CurrentChat.Session.Playing),
      HasChat = vm.Poll(() => CurrentChat.Session.Display.Length != 0),
    };
}
