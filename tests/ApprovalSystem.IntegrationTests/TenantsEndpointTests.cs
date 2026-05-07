using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApprovalSystem.IntegrationTests;

public class TenantsEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public TenantsEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> LoginAsApplicantAsync(string email, string password = "Demo123!", string tenantCode = "demo")
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new { tenantCode, email, password });
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var token = doc.GetProperty("data").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<HttpClient> LoginAsSystemAdminAsync()
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "admin@system.local",
            password = "Admin123!",
        });
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var token = doc.GetProperty("data").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Unauthenticated_Returns401()
    {
        var resp = await _factory.CreateClient().GetAsync("/api/admin/tenants");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task ApplicantAccess_Returns403()
    {
        var c = await LoginAsApplicantAsync("yamada@demo.local");
        var resp = await c.GetAsync("/api/admin/tenants");
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task TimeManagerAccess_Returns403()
    {
        var c = await LoginAsApplicantAsync("suzuki@demo.local");
        var resp = await c.GetAsync("/api/admin/tenants");
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task SystemAdmin_FullCycle()
    {
        var sa = await LoginAsSystemAdminAsync();

        // 一覧
        var listResp = await sa.GetAsync("/api/admin/tenants");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var listDoc = await listResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(listDoc.GetProperty("data").GetArrayLength() >= 1);

        // 新規テナント作成（毎回ユニークな code）
        var code = $"acme-{Guid.NewGuid():N}".Substring(0, 16);
        var createResp = await sa.PostAsJsonAsync("/api/admin/tenants", new
        {
            code,
            name = "ACME Inc.",
            initialAdmin = new
            {
                email = $"admin@{code}.local",
                displayName = "ACME 管理者",
                password = "InitPass1!",
            },
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var newId = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        // 詳細
        var detailResp = await sa.GetAsync($"/api/admin/tenants/{newId}");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);

        // 統計（新規なのでゼロ）
        var statsResp = await sa.GetAsync($"/api/admin/tenants/{newId}/stats");
        Assert.Equal(HttpStatusCode.OK, statsResp.StatusCode);
        var stats = (await statsResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(1, stats.GetProperty("userCount").GetInt32());  // initialAdmin
        Assert.Equal(0, stats.GetProperty("applicationCount").GetProperty("total").GetInt32());

        // 更新
        var updResp = await sa.PutAsJsonAsync($"/api/admin/tenants/{newId}",
            new { name = "ACME 株式会社", isActive = true });
        Assert.Equal(HttpStatusCode.NoContent, updResp.StatusCode);

        // 無効化
        var delResp = await sa.DeleteAsync($"/api/admin/tenants/{newId}");
        Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);

        // 無効化後の login は 403 (TenantInactive)
        var loginAfter = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = code,
            email = $"admin@{code}.local",
            password = "InitPass1!",
        });
        Assert.Equal(HttpStatusCode.Forbidden, loginAfter.StatusCode);
    }

    [Fact]
    public async Task Create_DuplicateCode_Returns409()
    {
        var sa = await LoginAsSystemAdminAsync();
        var resp = await sa.PostAsJsonAsync("/api/admin/tenants", new
        {
            code = "demo",                   // 既存
            name = "重複テナント",
            initialAdmin = new
            {
                email = "x@y.local",
                displayName = "X",
                password = "InitPass1!",
            },
        });
        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
    }

    [Fact]
    public async Task Create_InvalidPassword_Returns400()
    {
        var sa = await LoginAsSystemAdminAsync();
        var resp = await sa.PostAsJsonAsync("/api/admin/tenants", new
        {
            code = $"x-{Guid.NewGuid():N}".Substring(0, 12),
            name = "X",
            initialAdmin = new
            {
                email = "x@y.local",
                displayName = "X",
                password = "abc",
            },
        });
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }
}
