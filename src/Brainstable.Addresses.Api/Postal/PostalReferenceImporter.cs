using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Brainstable.Addresses.Contracts;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Postal;

internal sealed record PostalReferenceSnapshot(
    Uri SourceUrl,
    IReadOnlyList<PostalOffice> Offices);

internal interface IPostalReferenceImporter
{
    Task<PostalReferenceSnapshot> DownloadAsync(CancellationToken cancellationToken);
}

/// <summary>Скачивает Pindx.zip со страницы Почты России и разбирает DBF.</summary>
internal sealed class PostalReferenceImporter : IPostalReferenceImporter
{
    private static readonly Regex ZipLinkRegex = new(
        @"(?is)href\s*=\s*[""'](?<url>[^""']*P_Indx[^""']*\.zip)[""']",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly PostalReferenceOptions _options;
    private readonly ILogger<PostalReferenceImporter> _logger;

    public PostalReferenceImporter(
        IHttpClientFactory httpClientFactory,
        IOptions<PostalReferenceOptions> options,
        ILogger<PostalReferenceImporter> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<PostalReferenceSnapshot> DownloadAsync(CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

        var zipUri = await ResolveZipUriAsync(timeoutCts.Token);
        var zipBytes = await DownloadBytesAsync(
            zipUri,
            _options.MaxDownloadBytes,
            timeoutCts.Token);

        using var archive = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read);
        var dbfEntry = archive.Entries
            .Where(entry => entry.Name.EndsWith(".dbf", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(entry => entry.Length)
            .FirstOrDefault();
        if (dbfEntry is null)
        {
            throw new InvalidDataException("В архиве справочника Почты России нет DBF-файла.");
        }

        if (dbfEntry.Length <= 0 || dbfEntry.Length > _options.MaxDownloadBytes)
        {
            throw new InvalidDataException("Размер DBF-файла справочника Почты России недопустим.");
        }

        await using var dbfStream = dbfEntry.Open();
        using var buffer = new MemoryStream((int)dbfEntry.Length);
        await dbfStream.CopyToAsync(buffer, timeoutCts.Token);
        var offices = PostalDbfParser.Parse(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
        if (offices.Count == 0)
        {
            throw new InvalidDataException("Справочник Почты России не содержит записей.");
        }

        _logger.LogInformation(
            "Справочник Почты России загружен: {Count} записей из {SourceUrl}.",
            offices.Count,
            zipUri);
        return new PostalReferenceSnapshot(zipUri, offices);
    }

    private async Task<Uri> ResolveZipUriAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_options.ZipUrl))
        {
            return new Uri(_options.ZipUrl.Trim(), UriKind.Absolute);
        }

        var pageUri = new Uri(_options.SourcePageUrl, UriKind.Absolute);
        var pageBytes = await DownloadBytesAsync(
            pageUri,
            Math.Min(_options.MaxDownloadBytes, 5_000_000),
            cancellationToken);
        var html = Encoding.UTF8.GetString(pageBytes);
        var match = ZipLinkRegex.Match(html);
        if (!match.Success)
        {
            throw new InvalidDataException(
                "На странице Почты России не найдена ссылка на актуальный Pindx.zip. " +
                "При необходимости задайте PostalReference:ZipUrl вручную.");
        }

        var link = WebUtility.HtmlDecode(match.Groups["url"].Value.Trim());
        return Uri.TryCreate(link, UriKind.Absolute, out var absolute)
            ? absolute
            : new Uri(pageUri, link);
    }

    private async Task<byte[]> DownloadBytesAsync(
        Uri uri,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient(PostalHttpClients.Reference);
        using var response = await client.GetAsync(
            uri,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Сервер Почты России вернул HTTP {(int)response.StatusCode} при загрузке {uri}.");
        }

        if (response.Content.Headers.ContentLength is { } contentLength && contentLength > maxBytes)
        {
            throw new InvalidDataException("Размер файла справочника Почты России превышает допустимый.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                throw new InvalidDataException("Размер файла справочника Почты России превышает допустимый.");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }
}

internal static class PostalHttpClients
{
    public const string Reference = "PostalReference";
}
