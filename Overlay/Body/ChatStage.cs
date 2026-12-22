using ElementChat.Chat;
using ElementChat.Overlay.Feed;
using ElementChat.Session;

namespace ElementChat.Overlay.Body;

/// <summary>
/// What one chat element's previews show on its editing screen: the stream's
/// chat when there is some, else the sample; the sample whenever the player
/// asks to see it while the chat is live; and the sample arriving one message
/// at a time while it plays. It belongs to the element, so it outlives undo,
/// which replaces the settings; it is never saved, and the game never reads it.
/// </summary>
internal sealed class ChatStage
{
  /// <summary>
  /// The stage of the editing screen that is open: its second scene is another
  /// element, which shows what this one shows (<see cref="ChatLook.Mirror"/>).
  /// Null while no editing screen is open. Game thread only.
  /// </summary>
  public static ChatStage Editing { get; set; }

  /// <summary>The player asked for the sample while the stream's chat could show.</summary>
  public bool Sample { get; private set; }

  /// <summary>Whether the sample's messages are arriving one at a time.</summary>
  public bool Playing => SamplePlayback.Read(this) != null;

  /// <summary>The sample, whatever the stream says.</summary>
  public void ShowSample() => Sample = true;

  /// <summary>The stream's chat again, when there is some; a sample that was arriving stops.</summary>
  public void ShowLive(bool korean)
  {
    Sample = false;
    if (Playing)
      SamplePlayback.Toggle(this, korean);
  }

  /// <summary>Starts the sample arriving from its first message, or stops it where it is.</summary>
  public void Play(bool korean) => SamplePlayback.Toggle(this, korean);

  /// <summary>What to show now, oldest first. Reading it tells the session the chat is still looked at.</summary>
  public ChatLine[] Lines(bool korean)
  {
    ChatLine[] chat = CurrentChat.Session.Display;
    if (chat.Length != 0 && !Sample)
      return chat;
    return SamplePlayback.Read(this) ?? ChatSamples.For(korean);
  }
}
