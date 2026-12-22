using System;
using ElementChat.Session;

namespace ElementChat.Editing.Connection;

// What the panel's buttons do: ask the session, and tell the player what came of it.
internal sealed class ConnectionCommands
{
  private readonly ConnectionForm _form;
  private readonly ConnectionText _text;
  private readonly Action<string, bool> _notice;
  private readonly Action _shake;

  public ConnectionCommands(ConnectionForm form, ConnectionText text, Action<string, bool> notice, Action shake)
  {
    _form = form;
    _text = text;
    _notice = notice;
    _shake = shake;
  }

  public void Paste(string copied)
  {
    if (!_form.Paste(copied))
      Refuse(_text.NothingToPaste);
  }

  public void Connect()
  {
    if (!_form.Connect(CurrentChat.Session, out bool remembers))
      Refuse(_text.NothingToConnect);
    else if (remembers)
      _notice(_text.ChannelSaved, false);
  }

  public void CheckNow()
  {
    if (!CurrentChat.Session.CanRetry)
      return;
    CurrentChat.Session.Retry();
    if (CurrentChat.Session.Video.Length != 0)
      _notice(_text.Checking, false);
  }

  public void Disconnect()
  {
    bool remembered = CurrentChat.Session.IsChannel;
    CurrentChat.Session.Disconnect();
    if (remembered)
      _notice(_text.AutoConnectOff, false);
  }

  // Says no the way a person does: the field shakes its head, and the notice says what would work.
  private void Refuse(string notice)
  {
    _notice(notice, true);
    _shake();
  }
}
