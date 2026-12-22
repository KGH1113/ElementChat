using System;
using System.IO;

namespace ElementChat.YouTube.LiveChat;

// Length-prefixed WebChannel frames can be fragmented or batched across reads.
// Scan the envelope without building an object tree for every notification.
internal sealed class PushFrames
{
  char[] frame = new char[1024];
  int length,
    used;
  bool body;
  public long Ack { get; private set; }
  public bool Complete => !body && length == 0;

  public bool Feed(char[] buffer, int count)
  {
    bool changed = false;
    for (int i = 0; i < count; i++)
    {
      char c = buffer[i];
      if (!body)
      {
        if (c == '\n')
        {
          body = length != 0;
          continue;
        }
        if (c < '0' || c > '9' || (length = length * 10 + c - '0') > 65536)
          throw new InvalidDataException();
      }
      else
      {
        if (used == frame.Length)
          Array.Resize(ref frame, frame.Length * 2);
        frame[used++] = c;
        if (used != length)
          continue;
        changed |= Inspect();
        body = false;
        length = used = 0;
      }
    }
    return changed;
  }

  // A batch may contain a duplicated message followed by a fresh noop.
  // Only an advancing envelope whose own payload carries a notice can wake us.
  bool Inspect()
  {
    ReadOnlySpan<char> text = frame.AsSpan(0, used);
    int depth = 0;
    bool quoted = false,
      fresh = false,
      changed = false;
    for (int i = 0; i < text.Length; i++)
    {
      char c = text[i];
      if (quoted && c == '\\')
      {
        i++;
        continue;
      }
      if (c == '"')
      {
        quoted = !quoted;
        continue;
      }
      if (quoted)
        continue;
      if (c == ']')
        depth--;
      if (c != '[')
        continue;
      depth++;
      int j = i + 1;
      if (depth == 2)
      {
        SkipSpace(text, ref j);
        int start = j;
        long id = 0;
        while (j < text.Length && text[j] >= '0' && text[j] <= '9')
          id = checked(id * 10 + text[j++] - '0');
        fresh = j > start && id > Ack && Consume(text, ref j, ",");
        if (fresh)
          Ack = id;
      }
      else if (depth >= 3 && j < text.Length && (text[j] == '"' || char.IsWhiteSpace(text[j])))
      {
        if (depth == 3 && (Consume(text, ref j, "\"stop\"") || Consume(text, ref j, "\"close\"")))
          throw new EndOfStreamException();
        if (
          fresh
          && !changed
          && Consume(text, ref j, "\"1\"")
          && Consume(text, ref j, ",")
          && Consume(text, ref j, "[")
          && Consume(text, ref j, "null")
          && Consume(text, ref j, ",")
          && Consume(text, ref j, "[")
        )
          changed = true;
      }
    }
    return changed;
  }

  static void SkipSpace(ReadOnlySpan<char> text, ref int offset)
  {
    while (offset < text.Length && char.IsWhiteSpace(text[offset]))
      offset++;
  }

  static bool Consume(ReadOnlySpan<char> text, ref int offset, string token)
  {
    SkipSpace(text, ref offset);
    if (!text.Slice(offset).StartsWith(token.AsSpan()))
      return false;
    offset += token.Length;
    return true;
  }
}
