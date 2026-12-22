using System.Collections.Generic;
using System.IO;
using ElementChat.Chat;
using ElementChat.YouTube.Web;
using Newtonsoft.Json;

namespace ElementChat.YouTube.LiveChat;

// Streams one chat response into a YouTubePage.
internal static class YouTubePageParser
{
  // Walk only the selected branches. In particular do not materialize thumbnails,
  // tracking parameters, context menus, banners or the duplicate Super Chat ticker.
  internal static YouTubePage Parse(TextReader input)
  {
    using var reader = WebJson.Open(input);
    var page = new YouTubePage();
    List<YouTubeItem> items = null;
    bool found = false,
      closed = false;
    if (!reader.Read() || reader.TokenType != JsonToken.StartObject)
      throw new JsonReaderException();
    while (reader.Read())
    {
      if (reader.TokenType == JsonToken.EndObject && reader.Depth == 0)
      {
        closed = true;
        break;
      }
      if (reader.TokenType != JsonToken.PropertyName)
        continue;
      string name = (string)reader.Value;
      int depth = reader.Depth;
      if (!reader.Read())
        throw new JsonReaderException();
      if (depth == 1 && name == "continuationContents" && reader.TokenType == JsonToken.StartObject)
        continue;
      if (depth == 2 && name == "liveChatContinuation" && reader.TokenType == JsonToken.StartObject)
      {
        found = true;
        continue;
      }
      if (found && depth == 3 && reader.TokenType == JsonToken.StartArray)
      {
        if (name == "continuations")
        {
          ContinuationReader.Read(reader, page);
          continue;
        }
        if (name == "actions")
        {
          while (reader.Read() && reader.TokenType != JsonToken.EndArray)
          {
            if (reader.TokenType != JsonToken.StartObject)
            {
              reader.Skip();
              continue;
            }
            var item = ChatActionReader.Read(reader);
            if (item == null)
              continue;
            items ??= new List<YouTubeItem>();
            if (items.Count >= 4096)
              throw new YouTubeFailure(ConnectionState.WebChanged);
            items.Add(item);
          }
          continue;
        }
      }
      reader.Skip();
    }
    if (!found || !closed || reader.Read())
      throw new YouTubeFailure(ConnectionState.WebChanged);
    // Hand off this completed list once. Empty cursors need no collection
    // and large bursts never need a second copy of the entire page.
    if (items != null)
      page.Items = items;
    return page;
  }
}
