using System.Text.Json;
using System.Text.Json.Serialization;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Fias;
using Brainstable.Addresses.GarIndex;
using Brainstable.Addresses.Geocoding;
using Brainstable.Addresses.Normalization;
using Brainstable.Addresses.Postal;
using Brainstable.Addresses.Routing;
using Brainstable.Addresses.WeatherStations;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.EventLog;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// API пишет журнал в консоль. Системный журнал Windows Event Log необязателен
// и недоступен под некоторыми учётными записями, поэтому отключаем только его.
if (OperatingSystem.IsWindows())
{
    builder.Logging.AddFilter<EventLogLoggerProvider>(null, LogLevel.None);
}

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
    });

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = ValidationProblemFactory.FromModelState;
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddSingleton<IAddressNormalizer, AddressNormalizer>();
builder.Services.AddOptions<GeocodingOptions>()
    .Bind(builder.Configuration.GetSection(GeocodingOptions.SectionName))
    .Validate(
        options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri) &&
                   (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps),
        "Geocoding:BaseUrl должен быть абсолютным HTTP- или HTTPS-адресом.")
    .Validate(
        options => !string.IsNullOrWhiteSpace(options.UserAgent) && options.UserAgent.Length <= 256,
        "Geocoding:UserAgent должен быть непустой строкой длиной до 256 символов.")
    .Validate(
        options => string.IsNullOrWhiteSpace(options.ContactEmail) ||
                   (options.ContactEmail.Contains('@') && !options.ContactEmail.Any(char.IsWhiteSpace)),
        "Geocoding:ContactEmail должен быть корректным адресом электронной почты или пустой строкой.")
    .Validate(
        options => !string.IsNullOrWhiteSpace(options.Language),
        "Geocoding:Language не должен быть пустым.")
    .Validate(
        options => options.TimeoutSeconds is >= 1 and <= 120,
        "Geocoding:TimeoutSeconds должен быть от 1 до 120.")
    .Validate(
        options => options.MinRequestIntervalMilliseconds is >= 0 and <= 60000,
        "Geocoding:MinRequestIntervalMilliseconds должен быть от 0 до 60000.")
    .Validate(
        options => options.CacheTtlMinutes is >= 0 and <= 10080,
        "Geocoding:CacheTtlMinutes должен быть от 0 до 10080.")
    .ValidateOnStart();

builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<NominatimRateLimiter>();
builder.Services.AddHttpClient<IGeocodingProvider, NominatimGeocodingProvider>((services, client) =>
{
    var options = services.GetRequiredService<IOptions<GeocodingOptions>>().Value;
    client.Timeout = Timeout.InfiniteTimeSpan;
    client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BuildUserAgent(options));
    client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
});
builder.Services.AddSingleton<IGeocodingService, GeocodingService>();
builder.Services.AddOptions<RoutingOptions>()
    .Bind(builder.Configuration.GetSection(RoutingOptions.SectionName))
    .Validate(
        options => !string.IsNullOrWhiteSpace(options.BaseUrl) && IsAbsoluteHttpUrl(options.BaseUrl),
        "Routing:BaseUrl должен быть абсолютным HTTP- или HTTPS-адресом.")
    .Validate(
        options => !string.IsNullOrWhiteSpace(options.Profile) &&
                   options.Profile.Length <= 32 &&
                   options.Profile.All(character => char.IsLetterOrDigit(character) || character is '-' or '_'),
        "Routing:Profile должен содержать от 1 до 32 латинских букв, цифр, дефиса или подчёркивания.")
    .Validate(
        options => options.TimeoutSeconds is >= 1 and <= 120,
        "Routing:TimeoutSeconds должен быть от 1 до 120.")
    .ValidateOnStart();
builder.Services.AddHttpClient<IRoutingProvider, OsrmRoutingProvider>((_, client) =>
{
    client.Timeout = Timeout.InfiniteTimeSpan;
    client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Brainstable.Addresses/1.0");
    client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
});
builder.Services.AddSingleton<IRoutingService, RoutingService>();
builder.Services.AddOptions<FiasOptions>()
    .Bind(builder.Configuration.GetSection(FiasOptions.SectionName))
    .Validate(options => IsAbsoluteHttpUrl(options.BaseUrl), "Fias:BaseUrl должен быть абсолютным HTTP- или HTTPS-адресом.")
    .Validate(options => IsAbsoluteHttpUrl(options.AuthUrl), "Fias:AuthUrl должен быть абсолютным HTTP- или HTTPS-адресом.")
    .Validate(options => IsAbsoluteHttpUrl(options.TokenScopeUrl), "Fias:TokenScopeUrl должен быть абсолютным HTTP- или HTTPS-адресом.")
    .Validate(options => options.AddressType is 1 or 2, "Fias:AddressType должен быть 1 (административное деление) или 2 (муниципальное).")
    .Validate(options => options.TimeoutSeconds is >= 1 and <= 120, "Fias:TimeoutSeconds должен быть от 1 до 120.")
    .Validate(options => options.TokenLifetimeMinutes is >= 1 and <= 1440, "Fias:TokenLifetimeMinutes должен быть от 1 до 1440.")
    .Validate(options => options.MatchCacheMinutes is >= 0 and <= 10080, "Fias:MatchCacheMinutes должен быть от 0 до 10080.")
    .Validate(options => options.MaxCandidates is >= 1 and <= 20, "Fias:MaxCandidates должен быть от 1 до 20.")
    .ValidateOnStart();

builder.Services.AddHttpClient(FiasHttpClients.Auth, client => client.Timeout = Timeout.InfiniteTimeSpan);
builder.Services.AddHttpClient(FiasHttpClients.Api, client => client.Timeout = Timeout.InfiniteTimeSpan);
builder.Services.AddSingleton<IFiasTokenProvider, FiasTokenProvider>();
builder.Services.AddSingleton<IFiasClient, FiasClient>();
builder.Services.AddSingleton<IFiasAddressService, FiasAddressService>();
builder.Services.AddOptions<GarIndexOptions>()
    .Bind(builder.Configuration.GetSection(GarIndexOptions.SectionName))
    .Validate(
        options => !options.Enabled ||
                   (!string.IsNullOrWhiteSpace(options.DatabasePath) && options.DatabasePath.Length <= 500),
        "GarIndex:DatabasePath должен быть непустым путём длиной до 500 символов.")
    .Validate(
        options => options.RefreshIntervalMinutes is >= 0 and <= 10080,
        "GarIndex:RefreshIntervalMinutes должен быть от 0 до 10080.")
    .Validate(
        options => options.MaxObjectsPerRefresh is >= 1 and <= 1000,
        "GarIndex:MaxObjectsPerRefresh должен быть от 1 до 1000.")
    .ValidateOnStart();
builder.Services.AddSingleton<IGarLocalIndex, GarLocalIndex>();
builder.Services.AddHostedService<GarIndexRefreshService>();
builder.Services.AddOptions<PostalReferenceOptions>()
    .Bind(builder.Configuration.GetSection(PostalReferenceOptions.SectionName))
    .Validate(
        options => !options.Enabled ||
                   (!string.IsNullOrWhiteSpace(options.DatabasePath) && options.DatabasePath.Length <= 500),
        "PostalReference:DatabasePath должен быть непустым путём длиной до 500 символов.")
    .Validate(options => IsAbsoluteHttpUrl(options.SourcePageUrl), "PostalReference:SourcePageUrl должен быть абсолютным HTTP- или HTTPS-адресом.")
    .Validate(
        options => string.IsNullOrWhiteSpace(options.ZipUrl) || IsAbsoluteHttpUrl(options.ZipUrl),
        "PostalReference:ZipUrl должен быть пустым или абсолютным HTTP- или HTTPS-адресом.")
    .Validate(
        options => options.RefreshIntervalMinutes is >= 0 and <= 43200,
        "PostalReference:RefreshIntervalMinutes должен быть от 0 до 43200.")
    .Validate(
        options => options.TimeoutSeconds is >= 1 and <= 300,
        "PostalReference:TimeoutSeconds должен быть от 1 до 300.")
    .Validate(
        options => options.MaxDownloadBytes is >= 1_000_000 and <= 200_000_000,
        "PostalReference:MaxDownloadBytes должен быть от 1000000 до 200000000.")
    .ValidateOnStart();
builder.Services.AddHttpClient(
    PostalHttpClients.Reference,
    client => client.Timeout = Timeout.InfiniteTimeSpan);
builder.Services.AddSingleton<IPostalReferenceImporter, PostalReferenceImporter>();
builder.Services.AddSingleton<IPostalReferenceService, PostalReferenceService>();
builder.Services.AddHostedService<PostalReferenceSyncService>();
builder.Services.AddSingleton<IWeatherStationCatalog, WeatherStationCatalog>();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "Brainstable.Addresses API";
        document.Info.Version = "v1";
        document.Info.Description =
            "REST API для нормализации российских адресов и определения координат по адресу.";
        return Task.CompletedTask;
    });
});
builder.Services.AddHealthChecks();

var app = builder.Build();

var geocodingOptions = app.Services.GetRequiredService<IOptions<GeocodingOptions>>().Value;
if (geocodingOptions.BaseUrl.Contains("nominatim.openstreetmap.org", StringComparison.OrdinalIgnoreCase) &&
    string.IsNullOrWhiteSpace(geocodingOptions.ContactEmail))
{
    app.Logger.LogWarning(
        "Не задан Geocoding:ContactEmail. Публичный Nominatim требует указать контактный email; " +
        "задайте его через переменную окружения Geocoding__ContactEmail или appsettings.");
}

app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapOpenApi();
app.MapScalarApiReference("/docs", options =>
{
    options
        .WithTitle("Brainstable.Addresses API")
        .WithOpenApiRoutePattern("/openapi/{documentName}.json");
});

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            timestamp = DateTimeOffset.UtcNow,
        });
    },
});

app.MapControllers();

app.Run();

static string BuildUserAgent(GeocodingOptions options)
{
    var userAgent = options.UserAgent.Trim();
    return string.IsNullOrWhiteSpace(options.ContactEmail)
        ? userAgent
        : $"{userAgent} (+mailto:{options.ContactEmail.Trim()})";
}

static bool IsAbsoluteHttpUrl(string? value) =>
    Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
    (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

public partial class Program;
