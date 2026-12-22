using System;
using ElementChat.YouTube.Web;
using Newtonsoft.Json;

namespace ElementChat.YouTube.LiveChat;

// The popout opens on top chat. Its header names the cursor for every live message.
internal static class LiveFilterReader
{
  private static readonly string[] Menu = { "liveChatHeaderRenderer", "viewSelector", "sortFilterSubMenuRenderer" };

  // A header can also hold icons, popup menus and tracking data. Only the
  // public live filter is needed. The order of its title and cursor varies.
  public static string Read(JsonTextReader reader, int part = 0)
  {
    string result = null;
    while (WebJson.Property(reader, out string key))
    {
      if (part < Menu.Length && key == Menu[part] && reader.TokenType == JsonToken.StartObject)
        result = Read(reader, part + 1);
      else if (part == Menu.Length && key == "subMenuItems" && reader.TokenType == JsonToken.StartArray)
      {
        while (reader.Read() && reader.TokenType != JsonToken.EndArray)
        {
          if (reader.TokenType != JsonToken.StartObject)
          {
            reader.Skip();
            continue;
          }
          string token = ReadFilter(reader);
          if (ContinuationReader.IsToken(token))
            result = token;
        }
      }
      else
        reader.Skip();
    }
    return result;
  }

  private static string ReadFilter(JsonTextReader reader)
  {
    string title = null,
      token = null;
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
        && ((depth == 1 && key == "continuation") || (depth == 2 && key == "reloadContinuationData"))
      )
        continue;
      if (depth == 1 && key == "title")
        title = reader.Value as string;
      if (depth == 3 && key == "continuation")
        token = reader.Value as string;
      reader.Skip();
    }
    return string.Equals(title, "Live chat", StringComparison.OrdinalIgnoreCase) || title == "실시간 채팅"
      ? token
      : null;
  }
}
