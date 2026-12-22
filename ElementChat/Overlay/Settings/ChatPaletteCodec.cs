using System;
using ElementKit;
using UnityEngine;

namespace ElementChat.Overlay.Settings;

/// <summary>
/// Paints as plain numbers. Each is its color, whether it follows the highlight
/// color and how many gradient stops it has; a gradient adds its kind, its three
/// points and its stops.
/// </summary>
internal static class ChatPaletteCodec
{
  public const int PaintCount = 8;

  private const int StopsLimit = 8;

  // The numbers of a solid paint, of a gradient beside its stops, and of one stop.
  private const int SolidSize = 6,
    GradientSize = 7,
    StopSize = 5;

  /// <summary>Writes <paramref name="paints"/> into <paramref name="reuse"/> when it has the right length.</summary>
  public static float[] Write(Paint[] paints, float[] reuse)
  {
    int length = 0;
    foreach (Paint paint in paints)
      length += Length(paint);
    float[] data = reuse != null && reuse.Length == length ? reuse : new float[length];
    int at = 0;
    foreach (Paint paint in paints)
      WritePaint(data, ref at, paint);
    return data;
  }

  /// <summary>
  /// Reads every paint, or answers false for numbers that are not a whole
  /// palette. <paramref name="paints"/> is then partly read: use none of it.
  /// </summary>
  public static bool TryRead(float[] data, Paint[] paints)
  {
    if (
      data == null
      || data.Length < PaintCount * SolidSize
      || data.Length > PaintCount * (SolidSize + GradientSize + StopSize * StopsLimit)
    )
      return false;
    foreach (float value in data)
      if (float.IsNaN(value) || float.IsInfinity(value))
        return false;
    int at = 0;
    for (int i = 0; i < paints.Length; i++)
      if (!TryReadPaint(data, ref at, out paints[i]))
        return false;
    return at == data.Length;
  }

  private static int Stops(Paint paint) =>
    paint?.IsGradient == true ? Math.Min(paint.Gradient.Stops.Count, StopsLimit) : 0;

  private static int Length(Paint paint)
  {
    int stops = Stops(paint);
    return stops > 0 ? SolidSize + GradientSize + StopSize * stops : SolidSize;
  }

  private static void WritePaint(float[] data, ref int at, Paint paint)
  {
    WriteColor(data, ref at, paint?.Color ?? Color.white);
    data[at++] = paint?.Highlight == true ? 1 : 0;
    int count = Stops(paint);
    data[at++] = count;
    if (count == 0)
      return;
    PaintGradient gradient = paint.Gradient;
    data[at++] = (int)gradient.Kind;
    WritePoint(data, ref at, gradient.Start);
    WritePoint(data, ref at, gradient.End);
    WritePoint(data, ref at, gradient.Across);
    for (int i = 0; i < count; i++)
    {
      PaintStop stop = gradient.Stops[i];
      data[at++] = stop?.Position ?? 0;
      WriteColor(data, ref at, stop?.Color ?? Color.white);
    }
  }

  private static void WriteColor(float[] data, ref int at, Color color)
  {
    data[at++] = color.r;
    data[at++] = color.g;
    data[at++] = color.b;
    data[at++] = color.a;
  }

  private static void WritePoint(float[] data, ref int at, Vector2 point)
  {
    data[at++] = point.x;
    data[at++] = point.y;
  }

  private static bool TryReadPaint(float[] data, ref int at, out Paint paint)
  {
    paint = null;
    if (at + SolidSize > data.Length)
      return false;
    paint = Paint.Solid(ReadColor(data, ref at));
    if (data[at] != 0 && data[at] != 1)
      return false;
    paint.Highlight = data[at++] == 1;
    int count = (int)data[at++];
    if (count != data[at - 1])
      return false;
    if (count == 0)
      return true;
    if (count < 2 || count > StopsLimit || at + GradientSize + StopSize * count > data.Length)
      return false;
    if (data[at] < 0 || data[at] > (int)PaintKind.Diamond || data[at] != (int)data[at])
      return false;
    PaintGradient gradient = paint.Gradient = new PaintGradient
    {
      Kind = (PaintKind)(int)data[at++],
      Start = ReadPoint(data, ref at),
      End = ReadPoint(data, ref at),
      Across = ReadPoint(data, ref at),
    };
    for (int i = 0; i < count; i++)
      gradient.Stops.Add(new PaintStop { Position = data[at++], Color = ReadColor(data, ref at) });
    return true;
  }

  private static Color ReadColor(float[] data, ref int at) => new(data[at++], data[at++], data[at++], data[at++]);

  private static Vector2 ReadPoint(float[] data, ref int at) => new(data[at++], data[at++]);
}
