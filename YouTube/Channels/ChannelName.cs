using System.Globalization;

namespace ElementChat.YouTube.Channels;

// Which names a channel can have.
internal static class ChannelName
{
  // "@name", up to 30 characters of letters, digits, marks and . _ - (any script).
  // Shortest allowed: 1 for Han/Hangul, 2 for Hiragana/Katakana/Ethiopic, 3 otherwise.
  // A mix of scripts takes the shortest minimum among them.
  public static string Handle(string text)
  {
    string name = text.Substring(1).Normalize(); // NFC so Korean pasted from macOS stays stable
    int minimum = 3;
    if (!Valid(name, true, out int length, ref minimum) || length < minimum || length > 30)
      return null;
    return "@" + name;
  }

  // The older "c/name" and "user/name" forms.
  public static bool IsLegacy(string name)
  {
    int minimum = 3;
    return name.Length >= 1 && name.Length <= 100 && Valid(name, false, out _, ref minimum);
  }

  private static bool Valid(string name, bool dots, out int length, ref int minimum)
  {
    bool word = false;
    length = 0;
    for (int i = 0; i < name.Length; i++)
    {
      char c = name[i];
      length++;
      if (c == '-' || c == '_' || (c == '.' && dots))
        continue;
      if (char.IsLetterOrDigit(name, i))
      {
        word = true;
        int point = char.ConvertToUtf32(name, i);
        if (char.IsHighSurrogate(c))
          i++;
        int need = Minimum(point);
        if (need < minimum)
          minimum = need;
        continue;
      }
      UnicodeCategory kind = CharUnicodeInfo.GetUnicodeCategory(name, i);
      if (kind == UnicodeCategory.NonSpacingMark || kind == UnicodeCategory.SpacingCombiningMark)
      {
        if (!word)
          return false;
        continue;
      }
      return false;
    }
    return word;
  }

  // Letters of Han/Hangul may stand alone, Hiragana/Katakana/Ethiopic need two.
  private static int Minimum(int p)
  {
    if (
      (p >= 0x1100 && p <= 0x11FF)
      || (p >= 0x3130 && p <= 0x318F)
      || (p >= 0xA960 && p <= 0xA97F)
      || (p >= 0xAC00 && p <= 0xD7FF)
      || (p >= 0x2E80 && p <= 0x2FDF)
      || (p >= 0x3400 && p <= 0x4DBF)
      || (p >= 0x4E00 && p <= 0x9FFF)
      || (p >= 0xF900 && p <= 0xFAFF)
      || (p >= 0x20000 && p <= 0x323AF)
    )
      return 1;
    if (
      (p >= 0x3040 && p <= 0x30FF)
      || (p >= 0x31F0 && p <= 0x31FF)
      || (p >= 0xFF66 && p <= 0xFF9F)
      || (p >= 0x1B000 && p <= 0x1B16F)
      || (p >= 0x1200 && p <= 0x139F)
      || (p >= 0x2D80 && p <= 0x2DDF)
      || (p >= 0xAB00 && p <= 0xAB2F)
    )
      return 2;
    return 3;
  }
}
