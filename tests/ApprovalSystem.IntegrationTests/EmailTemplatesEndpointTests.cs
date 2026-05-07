using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApprovalSystem.IntegrationTests;

public class EmailTemplatesEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public EmailTemplatesEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> LoginAsync(string email)
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = "demo", email, password = "Demo123!",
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
        var resp = await c.GetAsync("/api/email-templates");
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task Create_TenantWide_AndUpdate_AndDelete()
    {
        var c = await LoginAsync("suzuki@demo.local");
        // 既存重複回避のため、ランダムな EventType-RouteId 組み合わせは不可なので
        // テストごとに作成→削除のクリーンアップを行う

        var ev = "Cancelled"; // テスト中ぶつかりにくい event
        // 既存テンプレートを掃除
        var existing = await c.GetAsync($"/api/email-templates?eventType={ev}");
        var doc = await existing.Content.ReadFromJsonAsync<JsonElement>();
        foreach (var t in doc.GetProperty("data").EnumerateArray())
        {
            if (!t.TryGetProperty("routeId", out var ridEl) || ridEl.ValueKind == JsonValueKind.Null)
            {
                var existingId = t.GetProperty("id").GetGuid();
                await c.DeleteAsync($"/api/email-templates/{existingId}");
            }
        }

        var createResp = await c.PostAsJsonAsync("/api/email-templates", new
        {
            routeId = (Guid?)null,
            eventType = ev,
            subjectTemplate = "件名 {{ application_number }}",
            bodyTemplate = "本文",
            isHtml = false,
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var id = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        // 同じ (tenant, route=null, event) で重複は 409
        var dupResp = await c.PostAsJsonAsync("/api/email-templates", new
        {
            routeId = (Guid?)null,
            eventType = ev,
            subjectTemplate = "別件名",
            bodyTemplate = "別本文",
            isHtml = false,
        });
        Assert.Equal(HttpStatusCode.Conflict, dupResp.StatusCode);

        // 更新
        var updResp = await c.PutAsJsonAsync($"/api/email-templates/{id}", new
        {
            routeId = (Guid?)null,
            eventType = ev,
            subjectTemplate = "更新件名",
            bodyTemplate = "更新本文",
            isHtml = true,
        });
        Assert.Equal(HttpStatusCode.NoContent, updResp.StatusCode);

        var detail = await c.GetFromJsonAsync<JsonElement>($"/api/email-templates/{id}");
        Assert.Equal("更新件名", detail.GetProperty("data").GetProperty("subjectTemplate").GetString());
        Assert.True(detail.GetProperty("data").GetProperty("isHtml").GetBoolean());

        // 削除
        var delResp = await c.DeleteAsync($"/api/email-templates/{id}");
        Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);
    }

    [Fact]
    public async Task Create_EmptySubject_Returns400()
    {
        var c = await LoginAsync("suzuki@demo.local");
        var resp = await c.PostAsJsonAsync("/api/email-templates", new
        {
            routeId = (Guid?)null,
            eventType = "Closed",
            subjectTemplate = "",
            bodyTemplate = "x",
            isHtml = false,
        });
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }
}
