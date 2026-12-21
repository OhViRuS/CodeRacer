using System.Collections.Concurrent;
using System.Net;

namespace CodeRacer.Server.Tests.TestDoubles;

/// <summary>Stands in for a web API: records every request and answers with a fixed status.</summary>
public sealed class RecordingHttpMessageHandler(HttpStatusCode status = HttpStatusCode.Created) : HttpMessageHandler
{
    public ConcurrentQueue<RecordedRequest> Requests { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Enqueue(new RecordedRequest(
            request.Method,
            request.RequestUri,
            request.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value)),
            body));
        return new HttpResponseMessage(status) { Content = new StringContent("{}") };
    }
}

public sealed record RecordedRequest(
    HttpMethod Method,
    Uri? Uri,
    IReadOnlyDictionary<string, string> Headers,
    string Body);
