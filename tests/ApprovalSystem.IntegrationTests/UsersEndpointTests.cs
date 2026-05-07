using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApprovalSystem.IntegrationTests;

public class UsersEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public UsersEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> LoginAsync(string email, string password = "Demo123!")
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = "demo", email, password,
        });
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var token = doc.GetProperty("data").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task List_AsApplicant_Returns403()
    {
        var c = await LoginAsync("yamada@demo.local");
        var resp = await c.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task List_AsTimeManager_ReturnsTenantUsers()
    {
        var c = await LoginAsync("suzuki@demo.local");
        var resp = await c.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var items = doc.GetProperty("data");
        Assert.True(items.GetArrayLength() >= 2);
    }

    [Fact]
    public async Task CreateUpdateDeactivate_AsTimeManager_Succeeds()
    {
        var c = await LoginAsync("suzuki@demo.local");

        // 一意なメールで作成
        var unique = $"new-{Guid.NewGuid():N}@demo.local";
        var createResp = await c.PostAsJsonAsync("/api/users", new
        {
            nameLast = "新規",
            nameFirst = "太郎",
            displayName = "新規 太郎",
            email = unique,
            department = "技術部",
            roles = new[] { "Applicant", "Approver" },
            password = "InitPass1!",
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var id = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        // 取得
        var getResp = await c.GetAsync($"/api/users/{id}");
        Assert.Equal(HttpStatusCode.OK, getResp.StatusCode);

        // 更新（部署変更 + パスワード変更）
        var updResp = await c.PutAsJsonAsync($"/api/users/{id}", new
        {
            nameLast = "新規",
            nameFirst = "太郎",
            displayName = "新規 太郎",
            email = unique,
            department = "技術部2",
            roles = new[] { "Applicant" },
            isActive = true,
            password = "NewPass2!",
        });
        Assert.Equal(HttpStatusCode.NoContent, updResp.StatusCode);

        // 無効化
        var delResp = await c.DeleteAsync($"/api/users/{id}");
        Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);
    }

    [Fact]
    public async Task Create_DuplicateEmail_Returns409()
    {
        var c = await LoginAsync("suzuki@demo.local");
        var resp = await c.PostAsJsonAsync("/api/users", new
        {
            nameLast = "重",
            nameFirst = "複",
            displayName = "重複",
            email = "yamada@demo.local",   // 既存
            department = "営業部",
            roles = new[] { "Applicant" },
            password = "InitPass1!",
        });
        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
    }

    [Fact]
    public async Task Create_InvalidEmail_Returns400()
    {
        var c = await LoginAsync("suzuki@demo.local");
        var resp = await c.PostAsJsonAsync("/api/users", new
        {
            nameLast = "誤",
            nameFirst = "形",
            displayName = "誤形 式",
            email = "not-an-email",
            department = (string?)null,
            roles = new[] { "Applicant" },
            password = "InitPass1!",
        });
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }
}
