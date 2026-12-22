using ElementChat.Replay;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Replay;

internal static class ReplayPlayerTests
{
  public static void Run()
  {
    var player = new ReplayPlayer();
    player.Begin();
    var page = new ReplayPage
    {
      Lines = new[]
      {
        new ReplayLine { Text = "a", AgeMs = 100 },
        new ReplayLine { Text = "b" },
      },
    };
    player.Show(page, 5000);
    Check(player.NowMs == 5000 && player.Display.Length == 2, "A page is shown at its time");

    var before = player.Display;
    player.Apply(new ReplayExpiry { Ages = new[] { 1 } }, 9000);
    Check(player.Display == before, "A marker for another page is ignored");
    player.Apply(new ReplayExpiry { Ages = new[] { 4100, 0 } }, 9000);
    Check(player.Display == before, "A marker never makes a row newer");
    player.Apply(new ReplayExpiry { Ages = new[] { 6000, 4500 } }, 9000);
    Check(
      player.Display != before && player.Display[0].ArrivedMs == 3000 && player.Display[1].ArrivedMs == 4500,
      "A marker ages the rows"
    );
    Check(before[0].ArrivedMs == 4900, "Published rows are not changed");

    player.Apply((ReplayDelta)null, 9000);
    player.Apply(
      new ReplayDelta
      {
        Retained = new[] { 1, 0, 7, -1 },
        Added = new[]
        {
          null,
          new ReplayLine { Text = "c" },
        },
      },
      9000
    );
    Check(
      player.Display.Length == 2 && player.Display[0].Text == "b" && player.Display[1].Text == "c",
      "Unordered or unknown indices and missing rows are dropped"
    );
    player.End();
    Check(!player.Playing && player.Display.Length == 0 && player.NowMs == 0, "The end clears the player");
  }
}
