using System.Net;
using System.Text;
using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Fias;
using Brainstable.Addresses.Geocoding;
using Brainstable.Addresses.Postal;
using Brainstable.Addresses.Routing;

namespace Brainstable.Addresses.Tests;

public sealed class StubGeocodingProvider : IGeocodingProvider
{
    public Func<GeocodingQuery, CancellationToken, Task<GeocodingResult?>> Handler { get; set; } =
        (_, _) => Task.FromResult<GeocodingResult?>(null);

    public List<GeocodingQuery> Requests { get; } = [];

    public Func<ReverseGeocodingQuery, CancellationToken, Task<GeocodingResult?>> ReverseHandler { get; set; } =
        (_, _) => Task.FromResult<GeocodingResult?>(null);

    public List<ReverseGeocodingQuery> ReverseRequests { get; } = [];

    public Task<GeocodingResult?> GeocodeAsync(GeocodingQuery query, CancellationToken cancellationToken)
    {
        Requests.Add(query);
        return Handler(query, cancellationToken);
    }

    public Task<GeocodingResult?> ReverseGeocodeAsync(
        ReverseGeocodingQuery query,
        CancellationToken cancellationToken)
    {
        ReverseRequests.Add(query);
        return ReverseHandler(query, cancellationToken);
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

    public List<Dictionary<string, string>> RequestHeaders { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        RequestUris.Add(request.RequestUri!);
        RequestHeaders.Add(request.Headers.ToDictionary(
            header => header.Key,
            header => string.Join(",", header.Value),
            StringComparer.OrdinalIgnoreCase));
        return _responder(request, RequestUris.Count);
    }

    public static HttpResponseMessage JsonResponse(string json, HttpStatusCode statusCode = HttpStatusCode.OK) =>
        new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
}

internal sealed class StubHttpClientFactory : IHttpClientFactory
{
    private readonly IReadOnlyDictionary<string, HttpMessageHandler> _handlers;

    public StubHttpClientFactory(IReadOnlyDictionary<string, HttpMessageHandler> handlers)
    {
        _handlers = handlers;
    }

    public HttpClient CreateClient(string name) => new(_handlers[name], disposeHandler: false);
}

internal sealed class StubFiasClient : IFiasClient
{
    public Func<string, IReadOnlyList<FiasAddressItem>> SearchHandler { get; set; } =
        _ => [];

    public Func<Guid, IReadOnlyList<FiasAddressItem>> GuidHandler { get; set; } =
        _ => [];

    public Func<string, IReadOnlyList<FiasHintItem>> HintHandler { get; set; } =
        _ => [];

    public Func<FiasAddressFilter, IReadOnlyList<FiasAddressItem>> ItemsHandler { get; set; } =
        _ => [];

    public Func<string, IReadOnlyList<FiasAddressItem>> CadastralHandler { get; set; } =
        _ => [];

    public Func<long, long, bool> IsDescendantHandler { get; set; } =
        (_, _) => false;

    public Func<long, int, bool> HasDescendantsHandler { get; set; } =
        (_, _) => false;

    public List<string> SearchRequests { get; } = [];

    public List<Guid> GuidRequests { get; } = [];

    public List<string> HintRequests { get; } = [];

    public List<FiasAddressFilter> ItemsRequests { get; } = [];

    public List<string> CadastralRequests { get; } = [];

    public List<(long Ancestor, long Descendant)> DescendantRequests { get; } = [];

    public List<(long Parent, int UpToLevel)> HasDescendantsRequests { get; } = [];

    public Task<IReadOnlyList<FiasAddressItem>> SearchAddressItemsAsync(
        string searchString,
        CancellationToken cancellationToken)
    {
        SearchRequests.Add(searchString);
        return Task.FromResult(SearchHandler(searchString));
    }

    public Task<IReadOnlyList<FiasAddressItem>> GetAddressItemsByGuidAsync(
        Guid objectGuid,
        CancellationToken cancellationToken)
    {
        GuidRequests.Add(objectGuid);
        return Task.FromResult(GuidHandler(objectGuid));
    }

    public Task<IReadOnlyList<FiasHintItem>> GetAddressHintsAsync(
        string searchString,
        CancellationToken cancellationToken)
    {
        HintRequests.Add(searchString);
        return Task.FromResult(HintHandler(searchString));
    }

    public Task<IReadOnlyList<FiasAddressItem>> GetAddressItemsAsync(
        FiasAddressFilter filter,
        CancellationToken cancellationToken)
    {
        ItemsRequests.Add(filter);
        return Task.FromResult(ItemsHandler(filter));
    }

    public Task<IReadOnlyList<FiasAddressItem>> GetAddressItemsByCadastralNumberAsync(
        string cadastralNumber,
        CancellationToken cancellationToken)
    {
        CadastralRequests.Add(cadastralNumber);
        return Task.FromResult(CadastralHandler(cadastralNumber));
    }

    public Task<bool> IsDescendantAsync(
        long ancestorId,
        long descendantId,
        CancellationToken cancellationToken)
    {
        DescendantRequests.Add((ancestorId, descendantId));
        return Task.FromResult(IsDescendantHandler(ancestorId, descendantId));
    }

    public Task<bool> HasDescendantsAsync(
        long parentId,
        int upToLevel,
        CancellationToken cancellationToken)
    {
        HasDescendantsRequests.Add((parentId, upToLevel));
        return Task.FromResult(HasDescendantsHandler(parentId, upToLevel));
    }
}

internal sealed class StubPostalReferenceImporter : IPostalReferenceImporter
{
    public Func<CancellationToken, Task<PostalReferenceSnapshot>> Handler { get; set; } =
        _ => Task.FromResult(new PostalReferenceSnapshot(
            new Uri("https://www.pochta.ru/assets/P_Indx_test.zip"),
            []));

    public int Calls { get; private set; }

    public Task<PostalReferenceSnapshot> DownloadAsync(CancellationToken cancellationToken)
    {
        Calls++;
        return Handler(cancellationToken);
    }
}

internal sealed class StubRoutingProvider : IRoutingProvider
{
    public Func<RoutingQuery, CancellationToken, Task<RouteResponse?>> Handler { get; set; } =
        (_, _) => Task.FromResult<RouteResponse?>(null);

    public List<RoutingQuery> Requests { get; } = [];

    public Task<RouteResponse?> RouteAsync(
        RoutingQuery query,
        CancellationToken cancellationToken)
    {
        Requests.Add(query);
        return Handler(query, cancellationToken);
    }
}
