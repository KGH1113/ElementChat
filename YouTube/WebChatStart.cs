using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace ElementChat;

internal sealed class WebChatStart
{
  public string Token;
  public string Version;
  public string SignalConfig;

  // Use only the public chat page's own per-load configuration. Never persist it.
  static readonly Regex Signal = new Regex(
    @"""LIVE_CHAT_BASE_TANGO_CONFIG""\s*:\s*\{[^{}]{0,2048}?""apiKey""\s*:\s*""([A-Za-z0-9_-]{20,100})"""
  );
  static readonly Regex Data = new Regex(
    @"(?:window\[['""]ytInitialData['""]\]|(?:var\s+)?ytInitialData)\s*=\s*(?=\{)"
  );
  internal static readonly Regex Client = new Regex(@"""INNERTUBE_CLIENT_VERSION""\s*:\s*""([a-zA-Z0-9_.-]{1,80})""");

  internal static bool Valid(string token) => !string.IsNullOrEmpty(token) && token.Length <= 16384;

  static readonly byte[] DataMarker = Encoding.ASCII.GetBytes("ytInitialData");
  static readonly byte[] SignalMarker = Encoding.ASCII.GetBytes("\"LIVE_CHAT_BASE_TANGO_CONFIG\"");
  static readonly byte[] ClientMarker = Encoding.ASCII.GetBytes("\"INNERTUBE_CLIENT_VERSION\"");
  static readonly byte[] Consent = Encoding.ASCII.GetBytes("consent.youtube.com");
  static readonly byte[] SignIn = Encoding.ASCII.GetBytes("accounts.google.com");

  internal static Task<WebChatStart> ReadAsync(HttpResponseMessage response, CancellationToken cancel) =>
    YouTubeApi.ReadBoundedAsync(response, YouTubeApi.MaxBodyBytes, Parse, cancel);

  // The markers and values are ASCII. Decode only a small window around
  // each marker. One ASCII character corresponds to one original byte, so
  // multibyte page content before the JSON does not shift its start offset.
  static Match Find(byte[] bytes, int count, byte[] marker, Regex pattern, int width, out int start)
  {
    start = 0;
    int from = 0;
    for (int attempt = 0; attempt < 16; attempt++)
    {
      int offset = bytes.AsSpan(from, count - from).IndexOf(marker);
      if (offset < 0)
        break;
      int position = from + offset;
      start = Math.Max(0, position - 16);
      string fragment = Encoding.ASCII.GetString(bytes, start, Math.Min(width, count - start));
      var result = pattern.Match(fragment);
      if (result.Success)
        return result;
      from = position + marker.Length;
    }
    return Match.Empty;
  }

  static WebChatStart Parse(byte[] bytes, int count)
  {
    var match = Find(bytes, count, DataMarker, Data, 384, out int start);
    if (!match.Success)
      throw new YouTubeFailure(
        bytes.AsSpan(0, count).IndexOf(Consent) >= 0 || bytes.AsSpan(0, count).IndexOf(SignIn) >= 0
          ? ConnectionState.Forbidden
          : ConnectionState.WebChanged
      );
    int offset = start + match.Index + match.Length;
    using var buffer = new MemoryStream(bytes, offset, count - offset, false);
    using var input = new StreamReader(buffer, Encoding.UTF8, false);
    using var json = WebJson.Open(input);
    // Skip the default chat history. Selecting Live chat below supplies a fresh
    // batch, so expanding that first set of messages into a DOM is wasteful.
    string live = null,
      fallback = null;
    if (!json.Read() || json.TokenType != JsonToken.StartObject)
      throw new YouTubeFailure(ConnectionState.WebChanged);
    while (json.Read() && json.Depth > 0)
    {
      if (json.TokenType != JsonToken.PropertyName)
        continue;
      int depth = json.Depth;
      string key = (string)json.Value;
      if (!json.Read())
        throw new JsonReaderException();
      if (
        json.TokenType == JsonToken.StartObject
        && ((depth == 1 && key == "contents") || (depth == 2 && key == "liveChatRenderer"))
      )
        continue;
      if (depth == 2 && key == "messageRenderer")
        throw new YouTubeFailure(ConnectionState.Disabled);
      if (depth == 3)
      {
        if (key == "isReplay" && json.Value is true)
          throw new YouTubeFailure(ConnectionState.Ended);
        if (key == "header" && json.TokenType == JsonToken.StartObject)
        {
          live = ReadHeader(json);
          continue;
        }
        if (key == "continuations" && json.TokenType == JsonToken.StartArray)
        {
          var defaults = new YouTubePage();
          defaults.ReadCursors(json);
          fallback = defaults.NextToken;
          continue;
        }
      }
      json.Skip();
    }
    string token = Valid(live) ? live : fallback;
    if (json.TokenType != JsonToken.EndObject || json.Depth != 0)
      throw new YouTubeFailure(ConnectionState.WebChanged);
    string version = Find(bytes, count, ClientMarker, Client, 256, out _).Groups[1].Value;
    if (!Valid(token) || version.Length == 0)
      throw new YouTubeFailure(ConnectionState.WebChanged);
    return new WebChatStart
    {
      Token = token,
      Version = version,
      SignalConfig = Find(bytes, count, SignalMarker, Signal, 2304, out _).Groups[1].Value,
    };
  }

  static readonly string[] Menu = { "liveChatHeaderRenderer", "viewSelector", "sortFilterSubMenuRenderer" };

  // A header can also hold icons, popup menus and tracking data. Only the
  // public live filter is needed. The order of its title and cursor varies.
  static string ReadHeader(JsonTextReader reader, int part = 0)
  {
    string result = null;
    while (WebJson.Property(reader, out string key))
    {
      if (part < Menu.Length && key == Menu[part] && reader.TokenType == JsonToken.StartObject)
        result = ReadHeader(reader, part + 1);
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
          if (Valid(token))
            result = token;
        }
      }
      else
        reader.Skip();
    }
    return result;
  }

  static string ReadFilter(JsonTextReader reader)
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
