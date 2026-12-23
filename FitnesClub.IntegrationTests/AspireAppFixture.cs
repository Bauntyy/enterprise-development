using System.Net;
using Aspire.Hosting;
using Aspire.Hosting.Testing;

namespace FitnesClub.IntegrationTests;

/// <summary>
/// Фикстура для запуска инфраструктуры .NET Aspire (MS SQL Server + API) перед интеграционными тестами.
/// </summary>
public class AspireAppFixture : IAsyncLifetime
{
    private readonly IWebProxy _proxy = HttpClient.DefaultProxy;

    // Aspire обращается к DCP через loopback, в том числе по IPv6 (::1).
    private sealed class LocalBypassProxy(IWebProxy proxy) : IWebProxy
    {
        public ICredentials? Credentials { get => proxy.Credentials; set => proxy.Credentials = value; }
        public Uri? GetProxy(Uri destination) => destination.IsLoopback ? destination : proxy.GetProxy(destination);
        public bool IsBypassed(Uri host) => host.IsLoopback || proxy.IsBypassed(host);
    }

    public DistributedApplication App { get; private set; } = null!;
    public HttpClient ApiClient { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        HttpClient.DefaultProxy = new LocalBypassProxy(_proxy);
        var appHost = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.FitnesClub_AppHost>(["--Testing:Ephemeral=true"]);

        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        App = await appHost.BuildAsync();
        await App.StartAsync(cts.Token);
        await App.ResourceNotifications.WaitForResourceHealthyAsync("api", cts.Token);

        ApiClient = App.CreateHttpClient("api", "http");
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            ApiClient?.Dispose();
            if (App is not null)
            {
                await App.DisposeAsync();
            }
        }
        finally
        {
            HttpClient.DefaultProxy = _proxy;
        }
    }
}
