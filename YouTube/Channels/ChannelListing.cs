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
  private readonly JsonTextReader _reader;
  private string _channel;
  private List<string> _selected;

  private ChannelListing(JsonTextReader reader) => _reader = reader;

  public static string[] Read(TextReader input, string expected)
  {
    using var reader = WebJson.Open(input, 40);
    var listing = new ChannelListing(reader);
    if (!reader.Read() || reader.TokenType != JsonToken.StartObject)
      throw new YouTubeFailure(ConnectionState.WebChanged);
    listing.Visit("");
    if (reader.Read() || listing._channel != expected || listing._selected == null)
      throw new YouTubeFailure(ConnectionState.WebChanged);
    return listing._selected.ToArray();
  }

  // Objects and arrays are entered only along the paths requested by Fields.
  // Tab selection, titles and badges can all arrive after their contents.
  private void Visit(string parent)
  {
    if (_reader.TokenType == JsonToken.StartArray)
    {
      while (_reader.Read() && _reader.TokenType != JsonToken.EndArray)
      {
        if (_reader.TokenType == JsonToken.StartObject)
          Visit(parent);
        else
          _reader.Skip();
      }
      return;
    }
    if (_reader.TokenType != JsonToken.StartObject)
      return;
    while (WebJson.Property(_reader, out var key))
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
          _channel = _reader.Value as string;
          _reader.Skip();
          break;
        case ("tabs", "tabRenderer") when _reader.TokenType == JsonToken.StartObject:
          Tab();
          break;
        default:
          _reader.Skip();
          break;
      }
    }
  }

  private void Tab()
  {
    bool chosen = false;
    string title = null;
    List<string> ids = null;
    while (WebJson.Property(_reader, out var key))
    {
      if (key == "selected")
        chosen = _reader.Value is true;
      if (key == "title")
        title = _reader.Value as string;
      if (key == "content" && _reader.TokenType == JsonToken.StartObject)
        Grid(ids ??= new List<string>());
      else
        _reader.Skip();
    }
    if (!chosen)
      return;
    if (_selected != null)
      throw new YouTubeFailure(ConnectionState.WebChanged);
    // hl=en is requested. Some channels still return the Korean title.
    if (title is not ("Live" or "라이브"))
      ids?.Clear();
    _selected = ids ?? new List<string>();
  }

  // Only the rich grid's rows hold streams.
  private void Grid(List<string> ids)
  {
    while (WebJson.Property(_reader, out var key))
    {
      if (key == "richGridRenderer" && _reader.TokenType == JsonToken.StartObject)
        RichGrid(ids);
      else
        _reader.Skip();
    }
  }

  private void RichGrid(List<string> ids)
  {
    while (WebJson.Property(_reader, out var key))
    {
      if (key == "contents" && _reader.TokenType == JsonToken.StartArray)
        Rows(ids);
      else
        _reader.Skip();
    }
  }

  private void Rows(List<string> ids)
  {
    while (_reader.Read() && _reader.TokenType != JsonToken.EndArray)
    {
      if (_reader.TokenType != JsonToken.StartObject)
      {
        _reader.Skip();
        continue;
      }
      string id = ChannelCard.ReadLiveId(_reader);
      if (YouTubeInput.IsVideoId(id) && !ids.Contains(id) && ids.Count < 64)
        ids.Add(id);
    }
  }
}
