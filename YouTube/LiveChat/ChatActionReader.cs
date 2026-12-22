using ElementChat.YouTube.Web;
using Newtonsoft.Json;

namespace ElementChat.YouTube.LiveChat;

// One entry of a page's actions: a new message, a removal or a ban. Null for anything else.
internal static class ChatActionReader
{
  internal static YouTubeItem Read(JsonTextReader reader)
  {
    int start = reader.Depth;
    YouTubeItem result = null;
    while (reader.Read() && reader.Depth > start)
    {
      if (reader.TokenType != JsonToken.PropertyName)
        continue;
      string name = (string)reader.Value;
      if (!reader.Read())
        throw new JsonReaderException();
      if (reader.TokenType == JsonToken.StartObject)
      {
        switch (name)
        {
          case "addChatItemAction":
          case "item":
            continue;
          case "removeChatItemAction":
          case "markChatItemAsDeletedAction":
          case "markChatItemsByAuthorAsDeletedAction":
            string target = null,
              author = null;
            while (WebJson.Property(reader, out var field))
            {
              if (field == "targetItemId")
                target = reader.Value as string;
              if (field == "externalChannelId")
                author = reader.Value as string;
              reader.Skip();
            }
            if (ChatMessageReader.ValidId(target))
              result = new YouTubeItem { DeletedId = target };
            else if (ChatMessageReader.ValidId(author))
              result = new YouTubeItem { BannedAuthorId = author };
            continue;
          case "liveChatTextMessageRenderer":
          case "liveChatPaidMessageRenderer":
          case "liveChatPaidStickerRenderer":
          case "liveChatMembershipItemRenderer":
          case "liveChatSponsorshipsGiftPurchaseAnnouncementRenderer":
          case "liveChatSponsorshipsGiftRedemptionAnnouncementRenderer":
            result = ChatMessageReader.Read(reader, name);
            continue;
        }
      }
      reader.Skip();
    }
    return result;
  }
}
