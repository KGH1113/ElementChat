using System;
using System.Text;
using ElementChat.YouTube.Web;
using Newtonsoft.Json;

namespace ElementChat.YouTube.LiveChat;

// YouTube's rich text: runs of words and emoji, joined up to a length limit.
internal static class RunTextReader
{
  public static string Words(JsonTextReader reader, int max = 240)
  {
    int start = reader.Depth;
    string first = null;
    StringBuilder rest = null;
    while (reader.Read() && reader.Depth > start)
    {
      if (reader.TokenType != JsonToken.PropertyName)
        continue;
      string key = (string)reader.Value;
      if (!reader.Read())
        throw new JsonReaderException();
      if (key == "runs" && reader.TokenType == JsonToken.StartArray)
        continue;
      string part;
      if ((key == "text" || key == "simpleText") && reader.TokenType == JsonToken.String)
        part = (string)reader.Value;
      else if (key == "emoji" && reader.TokenType == JsonToken.StartObject)
      {
        part = Emoji(reader);
      }
      else
      {
        reader.Skip();
        continue;
      }
      if (string.IsNullOrEmpty(part))
        continue;
      if (first == null)
      {
        first = part;
        continue;
      }
      int remaining = max - (rest?.Length ?? first.Length);
      // A second run can be much longer than the entire display limit.
      if (remaining > 0)
        (rest ??= new StringBuilder(first)).Append(part, 0, Math.Min(remaining, part.Length));
    }
    return rest?.ToString() ?? first;
  }

  private static string Emoji(JsonTextReader reader)
  {
    string shortcut = null,
      label = null,
      id = null;
    while (WebJson.Property(reader, out var key))
    {
      if (key == "image" && reader.TokenType == JsonToken.StartObject)
        label = ImageLabel(reader);
      else if (key == "shortcuts" && reader.TokenType == JsonToken.StartArray)
      {
        while (reader.Read() && reader.TokenType != JsonToken.EndArray)
        {
          shortcut ??= reader.Value as string;
          reader.Skip();
        }
      }
      else
      {
        if (key == "emojiId")
          id = reader.Value as string;
        reader.Skip();
      }
    }
    return shortcut ?? label ?? id;
  }

  public static string ImageLabel(JsonTextReader reader)
  {
    string label = null;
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
        && ((depth == 1 && key == "accessibility") || (depth == 2 && key == "accessibilityData"))
      )
        continue;
      if (depth == 3 && key == "label")
        label = reader.Value as string;
      reader.Skip();
    }
    return label;
  }
}
