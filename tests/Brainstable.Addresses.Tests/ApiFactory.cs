using Brainstable.Addresses.Fias;
using Brainstable.Addresses.Geocoding;
using Brainstable.Addresses.Postal;
using Brainstable.Addresses.Routing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Brainstable.Addresses.Tests;

internal sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dataDirectory = Path.Combine(
        AppContext.BaseDirectory,
        "test-data",
        Guid.NewGuid().ToString("N"));

    public StubGeocodingProvider Geocoding { get; } = new();

    public StubFiasClient Fias { get; } = new();

    public StubPostalReferenceImporter Postal { get; } = new();

    public StubRoutingProvider Routing { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        Directory.CreateDirectory(_dataDirectory);
        builder.UseSetting("GarIndex:DatabasePath", Path.Combine(_dataDirectory, "gar-index.db"));
        builder.UseSetting("GarIndex:RefreshIntervalMinutes", "0");
        builder.UseSetting("PostalReference:DatabasePath", Path.Combine(_dataDirectory, "postal-reference.db"));
        builder.UseSetting("PostalReference:RefreshOnStartup", "false");
        builder.UseSetting("PostalReference:RefreshIntervalMinutes", "0");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IGeocodingProvider>();
            services.AddSingleton<IGeocodingProvider>(Geocoding);
            services.RemoveAll<IFiasClient>();
            services.AddSingleton<IFiasClient>(Fias);
            services.RemoveAll<IPostalReferenceImporter>();
            services.AddSingleton<IPostalReferenceImporter>(Postal);
            services.RemoveAll<IRoutingProvider>();
            services.AddSingleton<IRoutingProvider>(Routing);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
        {
            return;
        }

        try
        {
            Directory.Delete(_dataDirectory, recursive: true);
        }
        catch (IOException)
        {
            // Временный каталог мог остаться заблокированным после остановки SQLite.
        }
        catch (UnauthorizedAccessException)
        {
            // Очистка временного каталога не должна влиять на результат тестов.
        }
    }
}
