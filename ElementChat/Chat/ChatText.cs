using System;
using System.Text;

namespace ElementChat.Chat;

internal static class ChatText
{
  // The very same filter runs on remote input and replays from other users.
  // Keep the ordinary path allocation free. Do not allow TMP tags, hard line breaks,
  // escaped control strings, unpaired surrogates or direction overrides.
  public static string Clean(string source, int max)
  {
    if (string.IsNullOrEmpty(source) || max <= 0)
      return "";

    int count = Math.Min(max, source.Length);
    if (char.IsHighSurrogate(source[count - 1]))
      count--;
    StringBuilder changed = null;
    for (int i = 0; i < count; i++)
    {
      char c = source[i];
      if (char.IsHighSurrogate(c) && i + 1 < count && char.IsLowSurrogate(source[i + 1]))
      {
        changed?.Append(c).Append(source[i + 1]);
        i++;
        continue;
      }
      char safe = c switch
      {
        '<' => '‹',
        '>' => '›',
        '\\' => '＼',
        '\u2028' or '\u2029' or '\u200B' or '\u200E' or '\u200F' or '\uFEFF' => ' ',
        >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069' => ' ',
        _ => char.IsControl(c) || char.IsSurrogate(c) ? ' ' : c,
      };
      if (safe != c && changed == null)
        changed = new StringBuilder(count).Append(source, 0, i);
      changed?.Append(safe);
    }
    return (changed?.ToString() ?? (count == source.Length ? source : source.Substring(0, count))).Trim();
  }
}
