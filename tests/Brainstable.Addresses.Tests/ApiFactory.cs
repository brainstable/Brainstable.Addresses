using Brainstable.Addresses.Geocoding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Brainstable.Addresses.Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public StubGeocodingProvider Geocoding { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IGeocodingProvider>();
            services.AddSingleton<IGeocodingProvider>(Geocoding);
        });
    }
}
