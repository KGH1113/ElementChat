using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ElementChat.Chat;
using Newtonsoft.Json;

namespace ElementChat.YouTube.Web;

// Bounded, cancellable requests to youtube.com. One instance per connection.
// Never import browser cookies or follow a redirect that the caller did not ask for.
internal sealed class YouTubeHttp : IDisposable
{
  internal const int MaxBodyBytes = 4 * 1024 * 1024;
  private readonly HttpClient client;

  // The public web client version a youtube.com page states about itself.
  internal static readonly Regex ClientVersion = new Regex(
    @"""INNERTUBE_CLIENT_VERSION""\s*:\s*""([a-zA-Z0-9_.-]{1,80})"""
  );

  public YouTubeHttp()
    : this(
      new HttpClientHandler
      {
        UseCookies = false,
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
      }
    ) { }

  public YouTubeHttp(HttpMessageHandler handler)
  {
    client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
    client.DefaultRequestHeaders.TryAddWithoutValidation(
      "User-Agent",
      "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/145.0.0.0 Safari/537.36"
    );
  }

  public void Dispose() => client.Dispose();

  // Headers only, with no time limit or failure mapping of its own, for a caller
  // that holds a response open and decides what its status means.
  internal Task<HttpResponseMessage> Open(HttpRequestMessage request, CancellationToken cancel) =>
    client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel);

  internal Task<T> Send<T>(
    HttpRequestMessage request,
    Func<TextReader, T> parse,
    CancellationToken cancel,
    int maxBytes = MaxBodyBytes
  )
    where T : class =>
    SendStream(request, (response, token) => BoundedBody.ReadAsync(response, maxBytes, parse, token), cancel);

  internal async Task<T> SendStream<T>(
    HttpRequestMessage request,
    Func<HttpResponseMessage, CancellationToken, Task<T>> read,
    CancellationToken cancel,
    Func<Uri, T> redirect = null
  )
    where T : class
  {
    cancel.ThrowIfCancellationRequested();
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
    timeout.CancelAfter(TimeSpan.FromSeconds(20));
    try
    {
      using var response = await Open(request, timeout.Token).ConfigureAwait(false);
      int status = (int)response.StatusCode;
      if (redirect != null && (status is 301 or 302 or 303 or 307 or 308) && response.Headers.Location is Uri target)
        return redirect(target);
      if (!response.IsSuccessStatusCode)
        throw ResponseStatus.Failure(response);
      T result = await read(response, timeout.Token).ConfigureAwait(false);
      timeout.Token.ThrowIfCancellationRequested();
      return result ?? throw new YouTubeFailure(ConnectionState.WebChanged);
    }
    catch (Exception) when (timeout.IsCancellationRequested)
    {
      // Closing a Mono response may end a pending read with EOF or an I/O
      // exception. A cancelled session must never look like a broken page.
      cancel.ThrowIfCancellationRequested();
      throw new YouTubeFailure(ConnectionState.NetworkError);
    }
    catch (YouTubeFailure)
    {
      throw;
    }
    catch (JsonException)
    {
      throw new YouTubeFailure(ConnectionState.WebChanged);
    }
    catch (Exception)
    {
      cancel.ThrowIfCancellationRequested();
      throw new YouTubeFailure(ConnectionState.NetworkError);
    }
  }

  // ResponseHeadersRead releases HttpClient's own cancellation hook after the
  // headers. Some Mono streams ignore a token once a socket read is in flight.
  internal static CancellationTokenRegistration AbortOnCancel(HttpResponseMessage response, CancellationToken cancel) =>
    cancel.Register(
      static state =>
      {
        try
        {
          ((HttpResponseMessage)state).Dispose();
        }
        catch (Exception)
        {
          // Teardown must not throw out of the cancellation timer callback.
        }
      },
      response
    );
}
