using ElementChat.Session;
using ElementChat.YouTube.Channels;
using ElementUI;

namespace ElementChat.Editing.Connection;

// The source field's own state: what it says and what that is understood as. Never part of undo.
internal sealed class ConnectionForm
{
  public ConnectionForm(string source)
  {
    Input = new State<string>(source);
    Holds = new State<InputKind>(SourceInput.Kind(source));
  }

  public State<string> Input { get; }
  public State<InputKind> Holds { get; }

  public void Type(string text) => Holds.Value = SourceInput.Kind(text);

  // Puts the stream or channel found in what was copied into the field; false when there is none.
  public bool Paste(string copied)
  {
    string video = YouTubeInput.VideoId(copied);
    string found = video ?? YouTubeInput.Channel(copied);
    if (found == null)
      return false;
    Input.Value = found;
    Holds.Value = video != null ? InputKind.Video : InputKind.Channel;
    return true;
  }

  // Connects what the field holds; false when the session refuses it. remembers: it was a channel.
  public bool Connect(IChatSession session, out bool remembers)
  {
    remembers = SourceInput.Kind(Input.Value) == InputKind.Channel;
    if (!session.Connect(Input.Value))
      return false;
    // What it was understood as, for the day it is back in the field.
    Input.Value = session.Source;
    Holds.Value = remembers ? InputKind.Channel : InputKind.Video;
    return true;
  }
}
