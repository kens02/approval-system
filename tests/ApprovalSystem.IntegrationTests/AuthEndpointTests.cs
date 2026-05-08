using System.Net;
using System.Net.Http.Headers;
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
        Assert.False(string.IsNullOrEmpty(data.GetProperty("refreshToken").GetString()));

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

    [Fact]
    public async Task Refresh_ReturnsNewTokens_AfterLogin()
    {
        var client = _factory.CreateClient();

        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = "demo",
            email = "yamada@demo.local",
            password = "Demo123!",
        });
        var loginDoc = await loginResp.Content.ReadFromJsonAsync<JsonElement>();
        var refreshToken = loginDoc.GetProperty("data").GetProperty("refreshToken").GetString()!;

        var resp = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken });

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var data = doc.GetProperty("data");
        Assert.False(string.IsNullOrEmpty(data.GetProperty("accessToken").GetString()));
        Assert.False(string.IsNullOrEmpty(data.GetProperty("refreshToken").GetString()));
        // ローテーション: 新トークンは旧トークンと異なる
        Assert.NotEqual(refreshToken, data.GetProperty("refreshToken").GetString());
    }

    [Fact]
    public async Task Refresh_Returns401_OnInvalidToken()
    {
        var client = _factory.CreateClient();

        var resp = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "invalid-token" });

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task Refresh_Returns401_OnReusedToken()
    {
        var client = _factory.CreateClient();

        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = "demo",
            email = "suzuki@demo.local",
            password = "Demo123!",
        });
        var loginDoc = await loginResp.Content.ReadFromJsonAsync<JsonElement>();
        var refreshToken = loginDoc.GetProperty("data").GetProperty("refreshToken").GetString()!;

        // 1 回目: 成功
        await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken });

        // 2 回目（使用済み）: 失敗
        var resp2 = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, resp2.StatusCode);
    }

    [Fact]
    public async Task Logout_Returns204_AndInvalidatesAccessToken()
    {
        // 各テストで独立したファクトリインスタンスを使うことでシングルトンの RevokedTokenStore が分離される
        var factory = _factory.WithWebHostBuilder(_ => { });
        var client = factory.CreateClient();

        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = "demo",
            email = "yamada@demo.local",
            password = "Demo123!",
        });
        var loginDoc = await loginResp.Content.ReadFromJsonAsync<JsonElement>();
        var data = loginDoc.GetProperty("data");
        var accessToken = data.GetProperty("accessToken").GetString()!;
        var refreshToken = data.GetProperty("refreshToken").GetString()!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var logoutResp = await client.PostAsJsonAsync("/api/auth/logout", new { refreshToken });
        Assert.Equal(HttpStatusCode.NoContent, logoutResp.StatusCode);

        // ログアウト後のアクセストークンは無効
        var healthResp = await client.GetAsync("/api/leave-balance/" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Unauthorized, healthResp.StatusCode);
    }

    [Fact]
    public async Task Logout_Returns401_WithoutAccessToken()
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/logout", new { refreshToken = "x" });
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }
}
