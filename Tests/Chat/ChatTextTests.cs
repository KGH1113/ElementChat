using ElementChat.Chat;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Chat;

internal static class ChatTextTests
{
  public static void Run()
  {
    Check(ChatText.Clean(" <size=900>\r\n안녕\u202e ", 40) == "‹size=900›  안녕", "TMP markup, controls and bidi");
    Check(ChatText.Clean("a\U0001F525b", 2) == "a" && ChatText.Clean("a\U0001F525b", 3).Length == 3, "split surrogate");
    Check(ChatText.Clean(null, 20) == "" && ChatText.Clean("\ud800x\udc00", 20) == "x", "malformed unicode");
  }
}
