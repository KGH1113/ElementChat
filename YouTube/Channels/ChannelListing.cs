using System;
using System.Collections.Generic;
using System.IO;
using ElementChat.Chat;
using ElementChat.YouTube.Web;
using Newtonsoft.Json;

namespace ElementChat.YouTube.Channels;

// Stream the small fields projection without allocating a JSON tree per poll.
// Only a live badge on a card inside the selected Live tab is authoritative.
internal sealed class ChannelListing
{
  readonly JsonTextReader reader;
  string channel;
  List<string> selected;

  ChannelListing(JsonTextReader reader) => this.reader = reader;

  internal static string[] Read(TextReader input, string expected)
  {
    using var reader = WebJson.Open(input, 40);
    var listing = new ChannelListing(reader);
    if (!reader.Read() || reader.TokenType != JsonToken.StartObject)
      throw new YouTubeFailure(ConnectionState.WebChanged);
    listing.Visit("");
    if (reader.Read() || listing.channel != expected || listing.selected == null)
      throw new YouTubeFailure(ConnectionState.WebChanged);
    return listing.selected.ToArray();
  }

  // Objects and arrays are entered only along the paths requested by Fields.
  // Tab selection, titles and badges can all arrive after their contents.
  void Visit(string parent)
  {
    if (reader.TokenType == JsonToken.StartArray)
    {
      while (reader.Read() && reader.TokenType != JsonToken.EndArray)
      {
        if (reader.TokenType == JsonToken.StartObject)
          Visit(parent);
        else
          reader.Skip();
      }
      return;
    }
    if (reader.TokenType != JsonToken.StartObject)
      return;
    while (WebJson.Property(reader, out var key))
    {
      switch (parent, key)
      {
        case ("", "metadata"):
        case ("metadata", "channelMetadataRenderer"):
        case ("", "contents"):
        case ("contents", "twoColumnBrowseResultsRenderer"):
        case ("twoColumnBrowseResultsRenderer", "tabs"):
          Visit(key);
          break;
        case ("channelMetadataRenderer", "externalId"):
          channel = reader.Value as string;
          reader.Skip();
          break;
        case ("tabs", "tabRenderer") when reader.TokenType == JsonToken.StartObject:
          Tab();
          break;
        default:
          reader.Skip();
          break;
      }
    }
  }

  void Tab()
  {
    bool chosen = false;
    string title = null;
    List<string> ids = null;
    while (WebJson.Property(reader, out var key))
    {
      if (key == "selected")
        chosen = reader.Value is true;
      if (key == "title")
        title = reader.Value as string;
      if (key == "content" && reader.TokenType == JsonToken.StartObject)
        Grid(ids ??= new List<string>());
      else
        reader.Skip();
    }
    if (!chosen)
      return;
    if (selected != null)
      throw new YouTubeFailure(ConnectionState.WebChanged);
    // hl=en is requested. Some channels still return the Korean title.
    if (title is not ("Live" or "라이브"))
      ids?.Clear();
    selected = ids ?? new List<string>();
  }

  // Only the rich grid's rows hold streams.
  void Grid(List<string> ids)
  {
    while (WebJson.Property(reader, out var key))
    {
      if (key == "richGridRenderer" && reader.TokenType == JsonToken.StartObject)
        RichGrid(ids);
      else
        reader.Skip();
    }
  }

  void RichGrid(List<string> ids)
  {
    while (WebJson.Property(reader, out var key))
    {
      if (key == "contents" && reader.TokenType == JsonToken.StartArray)
        Rows(ids);
      else
        reader.Skip();
    }
  }

  void Rows(List<string> ids)
  {
    while (reader.Read() && reader.TokenType != JsonToken.EndArray)
    {
      if (reader.TokenType != JsonToken.StartObject)
      {
        reader.Skip();
        continue;
      }
      string id = ChannelCard.ReadLiveId(reader);
      if (YouTubeInput.IsVideoId(id) && !ids.Contains(id) && ids.Count < 64)
        ids.Add(id);
    }
  }
}
