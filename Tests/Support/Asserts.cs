using System;

namespace ElementChat.Tests.Support;

internal static class Asserts
{
  internal static void Check(bool passed, string what)
  {
    if (!passed)
      throw new InvalidOperationException(what);
  }
}
