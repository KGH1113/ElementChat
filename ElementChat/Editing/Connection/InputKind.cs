namespace ElementChat.Editing.Connection;

// What the source field holds. Connect is offered only above Nothing; below it the field explains itself.
internal enum InputKind
{
  LinkHelp = -2,
  NameHelp = -1,
  Nothing = 0,
  Video = 1,
  Channel = 2,
}
