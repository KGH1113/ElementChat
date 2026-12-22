using System;
using ElementKit;
using UnityEngine;

namespace ElementChat.Overlay.Settings;

// In a DLL loaded by UMM, Unity's JsonUtility omits nested Paint classes.
// Keep the editor's full Paint bindings and round-trip them through a primitive
// array instead. Only run during settings saves, preview copies and loads.
public sealed partial class ChatSettings : ISerializationCallbackReceiver
{
  [SerializeField]
  float[] palette;

  const int PaintCount = 8;
  const int StopsLimit = 8;

  static int Stops(Paint paint) => paint?.IsGradient == true ? Math.Min(paint.Gradient.Stops.Count, StopsLimit) : 0;

  public void OnBeforeSerialize()
  {
    Saving();
    int length = PaintCount * 6;
    for (int i = 0; i < PaintCount; i++)
    {
      int count = Stops(PaintAt(i));
      if (count > 0)
        length += 7 + 5 * count;
    }
    if (palette == null || palette.Length != length)
      palette = new float[length];
    int at = 0;
    void ColorToArray(Color c)
    {
      palette[at++] = c.r;
      palette[at++] = c.g;
      palette[at++] = c.b;
      palette[at++] = c.a;
    }
    void Point(Vector2 p)
    {
      palette[at++] = p.x;
      palette[at++] = p.y;
    }
    for (int i = 0; i < PaintCount; i++)
    {
      var paint = PaintAt(i);
      ColorToArray(paint?.Color ?? Color.white);
      palette[at++] = paint?.Highlight == true ? 1 : 0;
      int count = Stops(paint);
      palette[at++] = count;
      if (count == 0)
        continue;
      var gradient = paint.Gradient;
      palette[at++] = (int)gradient.Kind;
      Point(gradient.Start);
      Point(gradient.End);
      Point(gradient.Across);
      for (int j = 0; j < count; j++)
      {
        var stop = gradient.Stops[j];
        palette[at++] = stop?.Position ?? 0;
        ColorToArray(stop?.Color ?? Color.white);
      }
    }
  }

  Paint PaintAt(int index) =>
    index switch
    {
      0 => NameColor,
      1 => MemberColor,
      2 => ModeratorColor,
      3 => OwnerColor,
      4 => PaidColor,
      5 => Background,
      6 => PaidBackground,
      _ => OutlineColor,
    };

  public void OnAfterDeserialize()
  {
    RestorePalette();
    Loaded();
  }

  void RestorePalette()
  {
    if (palette == null || palette.Length < PaintCount * 6 || palette.Length > PaintCount * (13 + 5 * StopsLimit))
      return;
    foreach (float value in palette)
      if (float.IsNaN(value) || float.IsInfinity(value))
        return;
    int at = 0;
    Color ReadColor() => new Color(palette[at++], palette[at++], palette[at++], palette[at++]);
    Vector2 Point() => new Vector2(palette[at++], palette[at++]);
    var paints = new Paint[PaintCount];
    for (int i = 0; i < PaintCount; i++)
    {
      if (at + 6 > palette.Length)
        return;
      var paint = paints[i] = Paint.Solid(ReadColor());
      if (palette[at] != 0 && palette[at] != 1)
        return;
      paint.Highlight = palette[at++] == 1;
      int count = (int)palette[at++];
      if (count != palette[at - 1])
        return;
      if (count == 0)
        continue;
      if (count < 2 || count > StopsLimit || at + 7 + 5 * count > palette.Length)
        return;
      if (palette[at] < 0 || palette[at] > (int)PaintKind.Diamond || palette[at] != (int)palette[at])
        return;
      var gradient = paint.Gradient = new PaintGradient
      {
        Kind = (PaintKind)(int)palette[at++],
        Start = Point(),
        End = Point(),
        Across = Point(),
      };
      for (int j = 0; j < count; j++)
        gradient.Stops.Add(new PaintStop { Position = palette[at++], Color = ReadColor() });
    }
    if (at != palette.Length)
      return;
    NameColor = paints[0];
    MemberColor = paints[1];
    ModeratorColor = paints[2];
    OwnerColor = paints[3];
    PaidColor = paints[4];
    Background = paints[5];
    PaidBackground = paints[6];
    OutlineColor = paints[7];
  }
}
