using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Matrimony.IntegrationTests;

/// <summary>Boots the real API host with a dummy connection string (no database touched by these endpoints).</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", "Host=localhost;Database=unused;Username=u;Password=p");
        builder.UseSetting("Jwt:SigningKey", "test-only-signing-key-0123456789abcdefghij");
        builder.UseSetting("Otp:HmacKey", "test-only-otp-hmac-key");
        builder.UseSetting("Database:SeedOnStartup", "false");
        builder.UseSetting("Photos:UrlSigningKey", "test-only-photo-url-signing-key-0123456789");
        builder.UseSetting("Storage:LocalRootPath", Path.Combine(Path.GetTempPath(), "matrimony-it-files"));
    }
}

public sealed class ApiSmokeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Liveness_is_healthy()
    {
        var res = await factory.CreateClient().GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Ping_returns_ok()
    {
        var res = await factory.CreateClient().GetAsync("/api/v1/ping");
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("ok", body!["status"].ToString());
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var res = await factory.CreateClient().GetAsync("/api/v1/ping");
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").Single());
    }

    [Fact]
    public async Task OpenApi_document_is_served_outside_production()
    {
        var res = await factory.CreateClient().GetAsync("/openapi/v1.json");
        res.EnsureSuccessStatusCode();
        Assert.Contains("/api/v1/Ping", await res.Content.ReadAsStringAsync());
    }
}
