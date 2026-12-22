using ElementChat.Session;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Session;

internal static class PlacementPauseTests
{
  public static void Run()
  {
    bool placed = false;
    int asked = 0;
    var pause = new PlacementPause(() =>
    {
      asked++;
      return placed;
    });
    pause.Viewed(1000);
    Check(!pause.Abandoned(6000) && asked == 0, "A recently read chat is not asked about");
    Check(pause.Abandoned(6001) && asked == 1, "Unread and unplaced");
    Check(!pause.Abandoned(6002) && asked == 1, "Ask again only after another grace period");
    placed = true;
    Check(!pause.Abandoned(12000) && asked == 2, "A placed element keeps the chat");
    Check(!new PlacementPause(null).Abandoned(long.MaxValue), "Nothing to ask");

    Check(!pause.ShouldResume(false), "Nothing to resume");
    pause.ResumeWhenPossible(true);
    Check(!pause.ShouldResume(true) && pause.ShouldResume(false), "Resume waits for the replay to end");
    pause.ResumeWhenPossible(false);
    Check(!pause.ShouldResume(false), "Cancel resuming");
  }
}
