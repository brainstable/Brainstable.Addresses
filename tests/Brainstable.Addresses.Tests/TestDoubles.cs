using System.Net;
using System.Text;
using Brainstable.Addresses.Geocoding;

namespace Brainstable.Addresses.Tests;

public sealed class StubGeocodingProvider : IGeocodingProvider
{
    public Func<GeocodingQuery, CancellationToken, Task<GeocodingResult?>> Handler { get; set; } =
        (_, _) => Task.FromResult<GeocodingResult?>(null);

    public List<GeocodingQuery> Requests { get; } = [];

    public Task<GeocodingResult?> GeocodeAsync(GeocodingQuery query, CancellationToken cancellationToken)
    {
        Requests.Add(query);
        return Handler(query, cancellationToken);
    }
}

internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, int, Task<HttpResponseMessage>> _responder;

    public StubHttpMessageHandler(Func<HttpRequestMessage, int, Task<HttpResponseMessage>> responder)
    {
        _responder = responder;
    }

    public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : this((request, _) => Task.FromResult(responder(request)))
    {
    }

    public List<Uri> RequestUris { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        RequestUris.Add(request.RequestUri!);
        return _responder(request, RequestUris.Count);
    }

    public static HttpResponseMessage JsonResponse(string json, HttpStatusCode statusCode = HttpStatusCode.OK) =>
        new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
}
