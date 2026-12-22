using System;
using ElementChat.Chat;
using ElementChat.Overlay.Feed;
using ElementChat.Overlay.Look;
using ElementChat.Overlay.Settings;
using ElementKit;
using UnityEngine;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Overlay;

internal static class LookTests
{
  public static void Run()
  {
    Words();
    Measures();
    Style();
    Console.WriteLine("PASS  Row words escape viewers' tags, measures survive bad layouts and roles pick their style");
  }

  private static void Words()
  {
    ChatRow Row(int role, string name, string text, string amount = "") =>
      new(
        0,
        new ChatLine
        {
          Role = role,
          Name = name,
          Text = text,
          Amount = amount,
        },
        true
      );
    var red = new Color(1, 0, 0, 1);
    var blue = new Color(0, 0, 1, 1);
    Check(
      ChatWords.Run(Row(ChatLine.Viewer, "A<b>", "x\\n\n"), true, true, true, red, blue)
        == "<color=#FF0000FF>A‹b› :</color> x＼n ",
      "A viewer's name and words open no tag"
    );
    Check(
      ChatWords.Run(Row(ChatLine.Paid, "A", "hi", "$5"), true, true, true, red, blue)
        == "<color=#FF0000FF>A</color> <color=#0000FFFF>$5</color> hi",
      "An amount takes the colon's place"
    );
    Check(
      ChatWords.Run(Row(ChatLine.Member, "A", "hi"), true, false, true, red, blue)
        == "<space=1.14em><color=#FF0000FF>A</color> hi",
      "Room for a badge before the name"
    );
    Check(ChatWords.Run(Row(ChatLine.Member, "A", "hi"), false, true, true, red, blue) == "hi", "Names off");
    Check(
      ChatWords.NameWords("A", true, true) == "A :"
        && ChatWords.NameWords("A", true, false) == "A"
        && ChatWords.NameWords("A", false, true) == ""
        && ChatWords.NameWords("", true, true) == "",
      "Name as its own text"
    );
  }

  private static void Measures()
  {
    Check(
      ChatMeasures.Size(float.NaN) == 20 && ChatMeasures.Size(1) == 8 && ChatMeasures.Size(500) == 96,
      "Text size limits"
    );
    Check(ChatMeasures.Corner(false, 12) == -1 && ChatMeasures.Corner(true, 11) == 12, "Even corners");
    Check(
      VisibleLines.HideMs(false, 30) == 0
        && VisibleLines.HideMs(true, 0) == 0
        && VisibleLines.HideMs(true, 1.5f) == 1500,
      "Hide time"
    );
  }

  private static void Style()
  {
    var settings = new ChatSettings { TextColor = Color.green, NameColor = Paint.Solid(Color.gray) };
    Check(ChatRowStyle.NameInk(ChatLine.Paid, settings).Equals(Color.green), "A Super Chat's name as its words");
    Check(
      ChatRowStyle.NameInk(ChatLine.Member, settings).Equals(settings.MemberColor.Color)
        && ChatRowStyle.NameInk(ChatLine.Viewer, settings).Equals(Color.gray),
      "Names by role"
    );
    settings.RoleColors = false;
    Check(ChatRowStyle.NameInk(ChatLine.Member, settings).Equals(Color.gray), "Names in one color");
    Check(
      ReferenceEquals(ChatRowStyle.BadgePaint(ChatLine.Owner, settings), settings.OwnerColor)
        && ReferenceEquals(ChatRowStyle.BadgePaint(ChatLine.Moderator, settings), settings.ModeratorColor)
        && ReferenceEquals(ChatRowStyle.BadgePaint(ChatLine.Member, settings), settings.MemberColor),
      "Badge paint by role"
    );
    Check(
      ChatRowStyle.BadgeOf(ChatLine.Paid, true, true) == 0
        && ChatRowStyle.BadgeOf(ChatLine.Owner, true, false) == 0
        && ChatRowStyle.BadgeOf(ChatLine.Owner, true, true) == ChatLine.Owner,
      "Who gets a badge"
    );
  }
}
