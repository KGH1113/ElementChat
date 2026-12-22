namespace ElementChat.Tests.Support
{
  internal static class WebFixture
  {
    public const string Html =
      @"<script>ytcfg.set({""INNERTUBE_CLIENT_VERSION"":""2.20261217.11.00""});window[""ytInitialData""] = {""contents"":{""liveChatRenderer"":{""continuations"":[{""timedContinuationData"":{""continuation"":""top""}}],""header"":{""liveChatHeaderRenderer"":{""viewSelector"":{""sortFilterSubMenuRenderer"":{""subMenuItems"":[{""title"":""Live chat"",""continuation"":{""reloadContinuationData"":{""continuation"":""live""}}}]}}}}}}};</script>";

    public static string Page(string message) =>
      @"{""continuationContents"":{""liveChatContinuation"":{
      ""continuations"":[{""invalidationContinuationData"":{""continuation"":""page-two"",""timeoutMs"":120000}}],
      ""actions"":[
        {""addChatItemAction"":{""item"":{""liveChatTextMessageRenderer"":{""id"":""1"",""message"":{""simpleText"":""deleted""}}}}},
        {""addChatItemAction"":{""item"":{""liveChatTextMessageRenderer"":{""id"":""2"",""authorName"":{""simpleText"":""Luna""},""authorExternalChannelId"":""viewer-id"",""authorBadges"":[{""liveChatAuthorBadgeRenderer"":{""customThumbnail"":{}}}],""message"":{""runs"":[{""text"":"""
      + message
      + @"""}]}}}}},
        {""removeChatItemAction"":{""targetItemId"":""1""}},
        {""addChatItemAction"":{""item"":{""liveChatPaidMessageRenderer"":{""id"":""4"",""authorName"":{""simpleText"":""Milo""},""message"":{""runs"":[{""text"":""GG!""}]},""purchaseAmountText"":{""simpleText"":""₩5,000""}}}}}
      ]}}}";
  }
}
