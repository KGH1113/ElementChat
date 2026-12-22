using System;
using System.Linq;
using System.Reflection;
using ElementChat.Overlay.Settings;
using ElementKit;
using UnityEngine;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Overlay;

internal static class PaletteTests
{
  public static void Run()
  {
    var settings = new ChatSettings();
    var palette = typeof(ChatSettings).GetField("palette", BindingFlags.NonPublic | BindingFlags.Instance);
    var paints = typeof(ChatSettings).GetFields().Where(f => f.FieldType == typeof(Paint)).ToArray();
    Check(paints.Length == 8, "Keep editable paint choices");
    for (int i = 0; i < paints.Length; i++)
    {
      var paint = Paint.Solid(new Color(i * .07f, .3f, .6f, .5f));
      if (i == 0)
        paint.Highlight = true;
      if (i >= 2)
      {
        paint.Gradient = new PaintGradient
        {
          Kind = (PaintKind)(i % 4),
          Start = new Vector2(i * .07f, .8f),
          Across = new Vector2(.12f, .3f),
          End = new Vector2(.44f, .52f),
        };
        for (int j = 0; j < 8; j++)
          paint.Gradient.Stops.Add(
            new PaintStop { Color = new Color(.2f, j * .01f, .6f, j * .12f), Position = j / 7f }
          );
      }
      paints[i].SetValue(settings, paint);
    }
    settings.OnBeforeSerialize();
    var encoded = (float[])palette.GetValue(settings);
    Check(settings.Format == ChatSettings.CurrentFormat, "Save current layout format");
    var copy = new ChatSettings { Format = settings.Format };
    palette.SetValue(copy, encoded);
    copy.OnAfterDeserialize();
    foreach (var field in paints)
    {
      var a = (Paint)field.GetValue(settings);
      var b = (Paint)field.GetValue(copy);
      Check(
        a.Color.Equals(b.Color) && a.Highlight == b.Highlight && a.IsGradient == b.IsGradient,
        "Persist " + field.Name
      );
      if (!a.IsGradient)
        continue;
      var x = a.Gradient;
      var y = b.Gradient;
      Check(
        x.Kind == y.Kind && x.Start.Equals(y.Start) && x.End.Equals(y.End) && x.Across.Equals(y.Across),
        "Gradient geometry"
      );
      Check(
        y.Stops.Count == 8
          && x.Stops.Zip(y.Stops)
            .All(p => p.First.Position == p.Second.Position && p.First.Color.Equals(p.Second.Color)),
        "All gradient stops"
      );
    }

    for (int count = 0; count < encoded.Length; count++)
    {
      var truncated = new ChatSettings { Format = settings.Format };
      var previous = truncated.NameColor;
      palette.SetValue(truncated, encoded[..count]);
      truncated.OnAfterDeserialize();
      Check(ReferenceEquals(truncated.NameColor, previous), "Never partially load a truncated palette");
    }
    var malformed = new ChatSettings { Format = settings.Format };
    var original = malformed.NameColor;
    var invalid = (float[])encoded.Clone();
    palette.SetValue(malformed, invalid);
    foreach (float bad in new[] { float.NaN, float.PositiveInfinity, -1f, 1.1f, 9f })
    {
      invalid[5] = bad;
      malformed.OnAfterDeserialize();
      Check(ReferenceEquals(malformed.NameColor, original), "Reject invalid palette counts atomically");
    }

    var old = new ChatSettings
    {
      Width = 410,
      FontSize = 18,
      ShowNames = false,
    };
    void Saved(ChatSettings settings, string name, object value) =>
      typeof(ChatSettings).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(settings, value);
    Saved(old, "Rows", 4);
    old.OnAfterDeserialize();
    Check(
      old.Format == ChatSettings.CurrentFormat
        && old.Outline == 0
        && !old.Badges
        && !old.FadeTop
        && !old.Colon
        && old.Height is > 100 and < 200
        && old.Lines == 2
        && old.LimitLines
        && old.Width == 410
        && old.FontSize == 18
        && !old.ShowNames,
      "Pre-outline saves keep their layout and omit new effects"
    );
    var counted = new ChatSettings { Format = 1, Outline = 3 };
    Saved(counted, "Rows", 10);
    Saved(counted, "TwoLines", false);
    counted.OnAfterDeserialize();
    Check(counted.Height > 250 && counted.Lines == 1 && counted.Outline == 3, "A count of messages becomes a height");
    old.Outline = 2;
    old.OnAfterDeserialize();
    Check(old.Outline == 2, "Legacy migration runs once");
    ChatPresets.Light(settings);
    settings.OnBeforeSerialize();
    palette.SetValue(copy, palette.GetValue(settings));
    copy.OnAfterDeserialize();
    Check(
      settings.ShowBackground && copy.Background.Color.r > .85f && settings.TextColor.r < .3f,
      "Readable Light colors"
    );
    Console.WriteLine(
      "PASS  Saved palettes include highlights, opacity, gradients, 8 stops and bright Light backgrounds"
    );
  }
}
