using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApprovalSystem.IntegrationTests;

public class AuthEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public AuthEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Login_ReturnsAccessToken_ForSeededDemoUser()
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = "demo",
            email = "yamada@demo.local",
            password = "Demo123!",
        });

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var data = doc.GetProperty("data");
        Assert.False(string.IsNullOrEmpty(data.GetProperty("accessToken").GetString()));
        Assert.True(data.GetProperty("expiresInSeconds").GetInt32() > 0);

        var user = data.GetProperty("user");
        Assert.Equal("yamada@demo.local", user.GetProperty("email").GetString());
        Assert.False(user.GetProperty("isSystemAdmin").GetBoolean());
    }

    [Fact]
    public async Task Login_ReturnsAccessToken_ForSystemAdmin_WithoutTenant()
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "admin@system.local",
            password = "Admin123!",
        });

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var user = doc.GetProperty("data").GetProperty("user");
        Assert.True(user.GetProperty("isSystemAdmin").GetBoolean());
    }

    [Fact]
    public async Task Login_Returns401_OnWrongPassword()
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = "demo",
            email = "yamada@demo.local",
            password = "wrong",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task Login_Returns401_OnUnknownTenant()
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = "no-such-tenant",
            email = "x@x.local",
            password = "x",
        });

        // Tenant not found は外部からは資格情報失敗と区別できない方が安全
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task Login_Returns400_WhenEmailMissing()
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = "demo",
            password = "x",
        });

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }
}
