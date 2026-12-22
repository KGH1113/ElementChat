using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.YouTube.Channels;
using ElementChat.YouTube.LiveChat;
using ElementChat.YouTube.Web;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.YouTube;

// Some game runtimes pass a token to the socket only when starting a read.
// Simulate a successful response that ignores all subsequent cancellation.
internal static class WebCancellationTests
{
  private sealed class StalledBody : MemoryStream
  {
    private readonly bool _eof;
    private readonly TaskCompletionSource<int> _read = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public readonly TaskCompletionSource Reading = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public bool Closed;

    public StalledBody(bool eof) => _eof = eof;

    public override bool CanSeek => false;

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ignored)
    {
      Reading.TrySetResult();
      return _read.Task;
    }

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ignored = default) =>
      new(ReadAsync(null, 0, 0, ignored));

    protected override void Dispose(bool disposing)
    {
      Closed = true;
      if (_eof)
        _read.TrySetResult(0);
      else
        _read.TrySetException(new IOException("socket closed"));
      base.Dispose(disposing);
    }
  }

  private sealed class Handler : HttpMessageHandler
  {
    public readonly StalledBody Body;

    public Handler(bool eof) => Body = new StalledBody(eof);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) =>
      Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(Body) });
  }

  public static async Task Run()
  {
    foreach (bool eof in new[] { false, true })
    foreach (bool channel in new[] { false, true })
    {
      var handler = new Handler(eof);
      using var api = new YouTubeApi(handler);
      using var web = new YouTubeHttp(handler);
      using var directory = new ChannelDirectory("@test", web);
      using var stop = new CancellationTokenSource();
      Task work = channel ? directory.LiveAsync(stop.Token) : api.ResolveAsync("abcdefghijk", stop.Token);
      await handler.Body.Reading.Task.WaitAsync(TimeSpan.FromSeconds(2));
      stop.Cancel();
      try
      {
        await work.WaitAsync(TimeSpan.FromSeconds(2));
        throw new Exception("Cancelled response unexpectedly succeeded");
      }
      catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
      Check(handler.Body.Closed, "cancel after headers closes the response body");
    }
    Console.WriteLine("PASS  Stalled chat and channel reads abort on disconnect (EOF and I/O failure)");
  }
}
