namespace ElementChat.Replay;

// The run TUFReplay is recording, as the recorder writes to it. Either member may throw.
internal interface IReplayRun
{
  bool IsRecording { get; }

  // False when the run keeps no more events.
  bool AddEvent(object value);
}
