using ElementChat.YouTube.Web;
using Newtonsoft.Json;

namespace ElementChat.YouTube.Channels;

// One card of the Live tab, in either of YouTube's two shapes.
internal struct ChannelCard
{
  private string _id;
  private bool _live;

  // Reads the card the reader stands on. Null unless it carries a live badge.
  public static string ReadLiveId(JsonTextReader reader)
  {
    var card = new ChannelCard();
    card.Visit(reader, "row");
    return card._live ? card._id : null;
  }

  private void Visit(JsonTextReader reader, string parent)
  {
    if (reader.TokenType == JsonToken.StartArray)
    {
      while (reader.Read() && reader.TokenType != JsonToken.EndArray)
      {
        if (reader.TokenType == JsonToken.StartObject)
          Visit(reader, parent);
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
        case ("row", "richItemRenderer"):
        case ("richItemRenderer", "content"):
        case ("content", "lockupViewModel"):
        case ("content", "videoRenderer"):
        case ("lockupViewModel", "contentImage"):
        case ("contentImage", "thumbnailViewModel"):
        case ("thumbnailViewModel", "overlays"):
        case ("overlays", "thumbnailBottomOverlayViewModel"):
        case ("thumbnailBottomOverlayViewModel", "badges"):
        case ("badges", "thumbnailBadgeViewModel"):
        case ("videoRenderer", "badges"):
        case ("badges", "metadataBadgeRenderer"):
        case ("videoRenderer", "thumbnailOverlays"):
        case ("thumbnailOverlays", "thumbnailOverlayTimeStatusRenderer"):
          Visit(reader, key);
          continue;
        case ("lockupViewModel", "contentId"):
        case ("videoRenderer", "videoId"):
          _id = reader.Value as string;
          break;
        case ("thumbnailBadgeViewModel", "badgeStyle"):
          _live |= reader.Value as string == "THUMBNAIL_OVERLAY_BADGE_STYLE_LIVE";
          break;
        case ("metadataBadgeRenderer", "style"):
          _live |= reader.Value as string == "BADGE_STYLE_TYPE_LIVE_NOW";
          break;
        case ("thumbnailOverlayTimeStatusRenderer", "style"):
          _live |= reader.Value as string == "LIVE";
          break;
      }
      reader.Skip();
    }
  }
}
