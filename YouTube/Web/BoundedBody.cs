using System;
using System.Buffers;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ElementChat.YouTube.Web;

// A response body no larger than its caller allows, read through pooled buffers.
// Null means the body was too large.
internal static class BoundedBody
{
  // Read directly into a rented buffer. Parsing text from that bounded buffer avoids
  // a second, page-sized UTF-16 string. Network reads remain cancellable on Mono.
  public static Task<T> ReadAsync<T>(
    HttpResponseMessage response,
    int max,
    Func<TextReader, T> parse,
    CancellationToken cancel
  )
    where T : class => ReadBuffer(response, max, parse, null, cancel);

  public static Task<T> ReadAsync<T>(
    HttpResponseMessage response,
    int max,
    Func<byte[], int, T> parse,
    CancellationToken cancel
  )
    where T : class => ReadBuffer(response, max, null, parse, cancel);

  // A parser borrows the buffer synchronously. Only the bytes actually read
  // belong to the response, and none of the buffer may escape the callback.
  private static async Task<T> ReadBuffer<T>(
    HttpResponseMessage response,
    int max,
    Func<TextReader, T> text,
    Func<byte[], int, T> binary,
    CancellationToken cancel
  )
    where T : class
  {
    long? declared = response.Content.Headers.ContentLength;
    if (declared > max)
      return null;
    using var abort = YouTubeHttp.AbortOnCancel(response, cancel);
    using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
    var pool = ArrayPool<byte>.Shared;
    byte[] bytes = pool.Rent(Math.Min(max, (int)(declared ?? 8192) + 1));
    int count = 0;
    try
    {
      while (true)
      {
        if (count == max)
        {
          // Distinguish an exact fit from an oversized chunked response.
          if (await stream.ReadAsync(new byte[1], 0, 1, cancel).ConfigureAwait(false) != 0)
            return null;
          break;
        }
        if (count == bytes.Length)
        {
          byte[] next = pool.Rent(Math.Min(max, count * 2));
          Buffer.BlockCopy(bytes, 0, next, 0, count);
          pool.Return(bytes, clearArray: true);
          bytes = next;
        }
        int read = await stream
          .ReadAsync(bytes, count, Math.Min(max, bytes.Length) - count, cancel)
          .ConfigureAwait(false);
        if (read == 0)
          break;
        count += read;
      }
      cancel.ThrowIfCancellationRequested();
      if (binary != null)
        return binary(bytes, count);
      using var buffer = new MemoryStream(bytes, 0, count, false);
      // The response is already in memory. Typical chat deltas need only
      // a small decoding buffer. Keep the usual size for large backlogs.
      using var reader = new StreamReader(buffer, Encoding.UTF8, false, count <= 8192 ? 128 : 1024);
      return text(reader);
    }
    finally
    {
      pool.Return(bytes, clearArray: true);
    }
  }
}
