using ElementChat.Chat;
using ElementChat.Overlay.Feed;
using ElementChat.Overlay.Look;
using ElementChat.Overlay.Settings;
using ElementChat.Session;

namespace ElementChat.Overlay.Body;

/// <summary>
/// What one body reads once a frame. The game shows the session's chat and
/// nothing else. Element's editors never hide a message as old and always have
/// something to place and style: a look's small preview its three specimen
/// messages, the editing screen what its stage shows, and any other preview the
/// chat, or the sample while there is none.
/// </summary>
internal sealed class ChatPoll
{
  private readonly ChatFeed _feed = new();
  private readonly ChatStage _stage;

  public ChatPoll(ChatStage stage) => _stage = stage;

  public ChatShown Read(ChatSettings settings, bool preview, bool korean) =>
    preview ? Preview(settings, korean) : Game(settings);

  private ChatShown Game(ChatSettings settings)
  {
    ChatLine[] chat = CurrentChat.Session.Display;
    long now = CurrentChat.Session.NowMs;
    long hideMs = VisibleLines.HideMs(settings.HideOld, settings.HideAfterSeconds);
    if (hideMs > 0 && now >= _feed.NextExpiry && !CurrentChat.Session.Playing)
      CurrentChat.Session.Expire();
    return _feed.Read(chat, now, Rows(settings), hideMs);
  }

  private ChatShown Preview(ChatSettings settings, bool korean)
  {
    ChatLine[] lines;
    if (settings.Sample == ChatSampleMode.Specimen)
      lines = ChatSamples.Specimen(korean);
    else
    {
      ChatStage stage = settings.Sample == ChatSampleMode.Mirror ? ChatStage.Editing ?? _stage : _stage;
      lines = stage.Lines(korean);
    }
    return _feed.Read(lines, 0, Rows(settings), 0);
  }

  private static int Rows(ChatSettings settings) => ChatMeasures.MostRows(settings.Height, settings.FontSize);
}
