using System;
using System.Buffers;
using System.IO;
using Newtonsoft.Json;

namespace ElementChat.YouTube.Web;

// Immutable once initialized. Only known keys are reused; never retain user
// content or an unbounded set of server-provided strings.
internal static class WebJson
{
  static readonly DefaultJsonNameTable Names = BuildNames();
  static readonly Buffers Pool = new();

  static DefaultJsonNameTable BuildNames()
  {
    var names = new DefaultJsonNameTable();
    const string fields =
      "contents twoColumnBrowseResultsRenderer tabs tabRenderer selected title content richGridRenderer "
      + "richItemRenderer lockupViewModel contentId contentImage thumbnailViewModel overlays thumbnailBottomOverlayViewModel "
      + "badges thumbnailBadgeViewModel badgeStyle videoRenderer videoId metadataBadgeRenderer style thumbnailOverlays "
      + "thumbnailOverlayTimeStatusRenderer metadata channelMetadataRenderer externalId "
      + "liveChatRenderer isReplay messageRenderer liveChatHeaderRenderer viewSelector sortFilterSubMenuRenderer subMenuItems "
      + "continuationContents liveChatContinuation continuations invalidationContinuationData invalidationId topic "
      + "reloadContinuationData timedContinuationData continuation timeoutMs actions addChatItemAction item "
      + "removeChatItemAction markChatItemAsDeletedAction markChatItemsByAuthorAsDeletedAction targetItemId externalChannelId "
      + "liveChatTextMessageRenderer liveChatPaidMessageRenderer liveChatPaidStickerRenderer liveChatMembershipItemRenderer "
      + "liveChatSponsorshipsGiftPurchaseAnnouncementRenderer liveChatSponsorshipsGiftRedemptionAnnouncementRenderer "
      + "id authorName authorExternalChannelId authorBadges liveChatAuthorBadgeRenderer icon iconType customThumbnail "
      + "message simpleText runs text emoji shortcuts emojiId image accessibility accessibilityData label sticker "
      + "purchaseAmountText headerSubtext primaryText header liveChatSponsorshipsHeaderRenderer "
      + "timestampUsec timestampText authorPhoto thumbnails url width height trackingParams contextMenuEndpoint clickTrackingParams";
    foreach (string field in fields.Split(' '))
      names.Add(field);
    return names;
  }

  sealed class Buffers : IArrayPool<char>
  {
    public char[] Rent(int minimumLength) => ArrayPool<char>.Shared.Rent(minimumLength);

    public void Return(char[] array)
    {
      if (array != null)
        ArrayPool<char>.Shared.Return(array, true);
    }
  }

  internal static JsonTextReader Open(TextReader input, int depth = 64) =>
    new(input)
    {
      ArrayPool = Pool,
      PropertyNameTable = Names,
      MaxDepth = depth,
      DateParseHandling = DateParseHandling.None,
    };

  // Enter on StartObject or after the previous value. On true the reader is
  // on the next value. The caller consumes the entire value, including arrays.
  internal static bool Property(JsonTextReader json, out string key)
  {
    if (!json.Read())
      throw new JsonReaderException();
    if (json.TokenType == JsonToken.EndObject)
    {
      key = null;
      return false;
    }
    if (json.TokenType != JsonToken.PropertyName)
      throw new JsonReaderException();
    key = (string)json.Value;
    if (!json.Read())
      throw new JsonReaderException();
    return true;
  }
}
