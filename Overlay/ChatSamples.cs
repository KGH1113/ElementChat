namespace ElementChat;

/// <summary>
/// The chat Element's editors show while there is none, so players can place
/// and style the element before a stream: a viewer, a member, a moderator, the
/// channel owner, a Super Chat and a message that wraps to a second line. The newest
/// three are a member, a Super Chat and the owner with a few words each: they
/// are the specimen every look's small preview shows, whatever the stream is
/// saying, and there they must fit whole (<see cref="ChatPresets.Thumbnail"/>).
/// Made once and only read; a session never sees them.
/// </summary>
internal static class ChatSamples
{
  private static readonly ChatLine[] Korean =
  {
    Line(ChatLine.Viewer, "루나", "안녕하세요!"),
    Line(ChatLine.Viewer, "Tempo117", "이 곡 진짜 좋아해요"),
    Line(ChatLine.Member, "민트초코", "오늘도 보러 왔어요"),
    Line(ChatLine.Viewer, "neon_k", "방금 그 구간 뭐예요"),
    Line(ChatLine.Viewer, "하늘", "ㅋㅋㅋㅋㅋㅋ"),
    Line(ChatLine.Moderator, "별", "채팅 규칙은 고정 댓글에서 확인해 주세요"),
    Line(ChatLine.Viewer, "RhythmFox", "3배속인데 전부 퍼펙트라니! 손캠도 같이 보고 싶어요"),
    Line(ChatLine.Member, "소라", "한 곡 더!"),
    Line(ChatLine.Paid, "카에데", "최고!", "₩10,000"),
    Line(ChatLine.Owner, "방장", "고마워요!"),
  };

  private static readonly ChatLine[] English =
  {
    Line(ChatLine.Viewer, "Luna", "hello!"),
    Line(ChatLine.Viewer, "Tempo117", "I love this song"),
    Line(ChatLine.Member, "mintchoco", "here again today"),
    Line(ChatLine.Viewer, "neon_k", "what was that part just now"),
    Line(ChatLine.Viewer, "Sky", "lol"),
    Line(ChatLine.Moderator, "Star", "Chat rules are in the pinned comment"),
    Line(ChatLine.Viewer, "RhythmFox", "All perfect at 3x speed! Can we see the hand cam too?"),
    Line(ChatLine.Member, "Sora", "one more!"),
    Line(ChatLine.Paid, "Kaede", "GG!", "$10.00"),
    Line(ChatLine.Owner, "Host", "Thank you!"),
  };

  private static readonly ChatLine[] KoreanSpecimen = Newest(Korean);

  private static readonly ChatLine[] EnglishSpecimen = Newest(English);

  /// <summary>The sample chat, oldest first, in the language players read Element in. The same array every time.</summary>
  public static ChatLine[] For(bool korean) => korean ? Korean : English;

  /// <summary>The three messages a look's small preview shows: a member's, a Super Chat and the owner's. The same array every time.</summary>
  public static ChatLine[] Specimen(bool korean) => korean ? KoreanSpecimen : EnglishSpecimen;

  private static ChatLine[] Newest(ChatLine[] chat) => new[] { chat[^3], chat[^2], chat[^1] };

  private static ChatLine Line(int role, string name, string text, string amount = "") =>
    new()
    {
      Role = role,
      Name = name,
      Text = text,
      Amount = amount,
    };
}
