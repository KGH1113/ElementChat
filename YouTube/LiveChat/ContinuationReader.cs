using System;
using ElementChat.YouTube.Web;
using Newtonsoft.Json;

namespace ElementChat.YouTube.LiveChat;

// The cursor a chat document offers for its next page, with its pace and push topic.
internal static class ContinuationReader
{
  internal static bool IsToken(string token) => !string.IsNullOrEmpty(token) && token.Length <= 16384;

  internal static void Read(JsonTextReader reader, YouTubePage page)
  {
    while (reader.Read() && reader.TokenType != JsonToken.EndArray)
    {
      if (reader.TokenType != JsonToken.StartObject)
      {
        reader.Skip();
        continue;
      }
      while (WebJson.Property(reader, out string name))
      {
        if (
          reader.TokenType != JsonToken.StartObject
          || name is not ("invalidationContinuationData" or "timedContinuationData" or "reloadContinuationData")
        )
        {
          reader.Skip();
          continue;
        }
        string token = null,
          topic = null;
        int delay = 5000;
        while (WebJson.Property(reader, out var key))
        {
          if (key == "continuation")
            token = reader.Value as string;
          if (key == "timeoutMs")
          {
            if (reader.Value is long time && time >= 0 && time <= int.MaxValue)
              delay = (int)time;
            else if (int.TryParse(reader.Value as string, out int parsed))
              delay = parsed;
          }
          if (key == "invalidationId" && reader.TokenType == JsonToken.StartObject)
          {
            while (WebJson.Property(reader, out var field))
            {
              if (field == "topic")
                topic = reader.Value as string;
              reader.Skip();
            }
          }
          else
            reader.Skip();
        }
        if (!IsToken(token) || (page.NextToken.Length != 0 && topic == null))
          continue;
        page.NextToken = token;
        page.IntervalMs = Math.Min(YouTubePage.MaxIntervalMs, Math.Max(1000, delay));
        page.Topic = topic;
      }
    }
  }
}
