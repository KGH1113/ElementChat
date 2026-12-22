using System;
using ElementChat.Chat;
using Newtonsoft.Json;

namespace ElementChat.YouTube.LiveChat;

// A message renderer as a chat line: its author, their role and what it says.
internal static class ChatMessageReader
{
  public static bool ValidId(string id) => !string.IsNullOrEmpty(id) && id.Length <= 512;

  public static YouTubeItem Read(JsonTextReader reader, string type)
  {
    int start = reader.Depth;
    string id = null,
      author = null,
      name = null,
      text = null,
      amount = null,
      fallback = null;
    int role =
      type == "liveChatTextMessageRenderer" ? ChatLine.Viewer
      : type.StartsWith("liveChatPaid", StringComparison.Ordinal) ? ChatLine.Paid
      : ChatLine.Member;
    while (reader.Read() && reader.Depth > start)
    {
      if (reader.TokenType != JsonToken.PropertyName)
        continue;
      string key = (string)reader.Value;
      if (!reader.Read())
        throw new JsonReaderException();
      if (reader.TokenType == JsonToken.String)
      {
        if (key == "id")
          id = (string)reader.Value;
        if (key == "authorExternalChannelId")
          author = (string)reader.Value;
      }
      else if (reader.TokenType == JsonToken.StartObject)
      {
        switch (key)
        {
          case "authorName":
            name = RunTextReader.Words(reader, 40);
            continue;
          case "message":
            text = RunTextReader.Words(reader);
            continue;
          case "purchaseAmountText":
            amount = RunTextReader.Words(reader, 24);
            continue;
          case "headerSubtext":
          case "primaryText":
            fallback = RunTextReader.Words(reader);
            continue;
          case "sticker":
            fallback = RunTextReader.ImageLabel(reader);
            continue;
          case "header":
          case "liveChatSponsorshipsHeaderRenderer":
            continue;
        }
      }
      else if (reader.TokenType == JsonToken.StartArray && key == "authorBadges")
      {
        role = Math.Max(role, Badges(reader));
        continue;
      }
      reader.Skip();
    }
    if (!ValidId(id))
      return null;
    text = ChatText.Clean(string.IsNullOrWhiteSpace(text) ? fallback : text, 240);
    amount = ChatText.Clean(amount, 24);
    if (text.Length == 0 && amount.Length == 0)
      return null;
    return new YouTubeItem
    {
      Id = id,
      AuthorId = ValidId(author) ? author : "",
      Line = new ChatLine
      {
        Name = ChatText.Clean(name, 40),
        Text = text,
        Amount = amount,
        Role = role,
      },
    };
  }

  private static int Badges(JsonTextReader reader)
  {
    int role = ChatLine.Viewer;
    int start = reader.Depth;
    while (reader.Read() && reader.Depth > start)
    {
      if (reader.TokenType != JsonToken.PropertyName)
        continue;
      string key = (string)reader.Value;
      int depth = reader.Depth - start;
      if (!reader.Read())
        throw new JsonReaderException();
      if (
        reader.TokenType == JsonToken.StartObject
        && ((depth == 2 && key == "liveChatAuthorBadgeRenderer") || (depth == 3 && key == "icon"))
      )
        continue;
      if (depth == 3 && key == "customThumbnail")
        role = Math.Max(role, ChatLine.Member);
      if (depth == 4 && key == "iconType")
      {
        if (reader.Value as string == "OWNER")
          role = ChatLine.Owner;
        if (reader.Value as string == "MODERATOR")
          role = Math.Max(role, ChatLine.Moderator);
      }
      reader.Skip();
    }
    return role;
  }
}
