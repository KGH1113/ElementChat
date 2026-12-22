using ElementChat.Chat;

namespace ElementChat.Overlay.Feed;

/// <summary>Read-only examples for the editor. None of these enter a session or replay.</summary>
internal static class ChatSamples
{
  private const string Paragraph = "Lorem ipsum dolor sit amet, consectetur adipiscing elit.";
  private const string LongParagraph = "Sed do eiusmod tempor incididunt ut labore et dolore magna aliqua.";

  private static readonly ChatLine[] Korean =
  {
    Line(ChatLine.Viewer, "시청자 1", "예시 채팅입니다."),
    Line(ChatLine.Viewer, "시청자 2", LongParagraph),
    Line(ChatLine.Member, "멤버 1", "멤버 채팅입니다."),
    Line(ChatLine.Viewer, "시청자 3", "여러 줄로 표시되는 예시 채팅입니다. 너비에 따라 줄바꿈이 달라집니다."),
    Line(ChatLine.Viewer, "시청자 4", "예시 채팅입니다."),
    Line(ChatLine.Moderator, "관리자", "관리자 채팅입니다."),
    Line(ChatLine.Viewer, "시청자 5", Paragraph),
    Line(ChatLine.Member, "멤버 2", "멤버 채팅입니다."),
    Line(ChatLine.Paid, "시청자 6", "후원 채팅입니다.", "₩10,000"),
    Line(ChatLine.Owner, "채널 주인", "채널 주인의 채팅입니다."),
  };

  private static readonly ChatLine[] English =
  {
    Line(ChatLine.Viewer, "Viewer 1", "Sample message."),
    Line(ChatLine.Viewer, "Viewer 2", LongParagraph),
    Line(ChatLine.Member, "Member 1", "Sample member message."),
    Line(ChatLine.Viewer, "Viewer 3", "This sample message wraps as the width of the chat changes."),
    Line(ChatLine.Viewer, "Viewer 4", "Sample message."),
    Line(ChatLine.Moderator, "Moderator", "Sample moderator message."),
    Line(ChatLine.Viewer, "Viewer 5", Paragraph),
    Line(ChatLine.Member, "Member 2", "Sample member message."),
    Line(ChatLine.Paid, "Viewer 6", "Sample Super Chat.", "$10.00"),
    Line(ChatLine.Owner, "Host", "Sample host message."),
  };

  // Keep thumbnail copy short enough for one line in every preset, including the amount.
  private static readonly ChatLine[] KoreanSpecimen =
  {
    Line(ChatLine.Member, "멤버", "예시 채팅"),
    Line(ChatLine.Paid, "후원자", "후원 채팅", "₩1,000"),
    Line(ChatLine.Owner, "방장", "예시 채팅"),
  };

  private static readonly ChatLine[] EnglishSpecimen =
  {
    Line(ChatLine.Member, "Member", "Sample"),
    Line(ChatLine.Paid, "Guest", "Super Chat", "$5"),
    Line(ChatLine.Owner, "Host", "Sample"),
  };

  /// <summary>Sample messages in arrival order, shared between both preview scenes.</summary>
  public static ChatLine[] For(bool korean) => korean ? Korean : English;

  /// <summary>Compact examples for all five preset thumbnails.</summary>
  public static ChatLine[] Specimen(bool korean) => korean ? KoreanSpecimen : EnglishSpecimen;

  private static ChatLine Line(int role, string name, string text, string amount = "") =>
    new()
    {
      Role = role,
      Name = name,
      Text = text,
      Amount = amount,
    };
}
