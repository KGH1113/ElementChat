using ElementChat.Chat;

namespace ElementChat.YouTube.LiveChat;

// Exactly one of Line, DeletedId and BannedAuthorId is set.
internal sealed class YouTubeItem
{
  public string Id = "";
  public string AuthorId = "";
  public ChatLine Line;
  public string DeletedId = "";
  public string BannedAuthorId = "";
}
