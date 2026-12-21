using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace ElementChat;

internal sealed class YouTubePage
{
  public string NextToken = "";
  public int IntervalMs = 5000;
  public bool HasContinuation => !string.IsNullOrEmpty(NextToken);

  // Invalidation pages sometimes advertise a multi-minute wait. Even a
  // half-open push socket must have a bounded way back to a fresh page.
  internal const int MaxIntervalMs = 30000;
  public string Topic;
  public IReadOnlyList<YouTubeItem> Items = Array.Empty<YouTubeItem>();

  internal void ReadCursors(JsonTextReader reader)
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
        if (!WebChatStart.Valid(token) || (NextToken.Length != 0 && topic == null))
          continue;
        NextToken = token;
        IntervalMs = Math.Min(MaxIntervalMs, Math.Max(1000, delay));
        Topic = topic;
      }
    }
  }

  // Walk only the selected branches. In particular do not materialize thumbnails,
  // tracking parameters, context menus, banners or the duplicate Super Chat ticker.
  internal static YouTubePage ParsePage(TextReader input)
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
          page.ReadCursors(reader);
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
            var item = Action(reader);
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

  static YouTubeItem Action(JsonTextReader reader)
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
            if (ValidId(target))
              result = new YouTubeItem { DeletedId = target };
            else if (ValidId(author))
              result = new YouTubeItem { BannedAuthorId = author };
            continue;
          case "liveChatTextMessageRenderer":
          case "liveChatPaidMessageRenderer":
          case "liveChatPaidStickerRenderer":
          case "liveChatMembershipItemRenderer":
          case "liveChatSponsorshipsGiftPurchaseAnnouncementRenderer":
          case "liveChatSponsorshipsGiftRedemptionAnnouncementRenderer":
            result = Message(reader, name);
            continue;
        }
      }
      reader.Skip();
    }
    return result;
  }

  static bool ValidId(string id) => !string.IsNullOrEmpty(id) && id.Length <= 512;

  static YouTubeItem Message(JsonTextReader reader, string type)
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
            name = Words(reader, 40);
            continue;
          case "message":
            text = Words(reader);
            continue;
          case "purchaseAmountText":
            amount = Words(reader, 24);
            continue;
          case "headerSubtext":
          case "primaryText":
            fallback = Words(reader);
            continue;
          case "sticker":
            fallback = ImageLabel(reader);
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

  static int Badges(JsonTextReader reader)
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

  static string ImageLabel(JsonTextReader reader)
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

  static string Emoji(JsonTextReader reader)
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

  static string Words(JsonTextReader reader, int max = 240)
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
}

// Exactly one of Line, DeletedId and BannedAuthorId is set.
internal sealed class YouTubeItem
{
  public string Id = "";
  public string AuthorId = "";
  public ChatLine Line;
  public string DeletedId = "";
  public string BannedAuthorId = "";
}
