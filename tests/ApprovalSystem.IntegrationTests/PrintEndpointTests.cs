using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApprovalSystem.IntegrationTests;

public class PrintEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public PrintEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient client, Guid userId)> LoginAsync(string email)
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = "demo", email, password = "Demo123!",
        });
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var data = doc.GetProperty("data");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", data.GetProperty("accessToken").GetString());
        var userId = data.GetProperty("user").GetProperty("id").GetGuid();
        return (client, userId);
    }

    [Fact]
    public async Task ListJson_AsTimeManager_ReturnsOk()
    {
        var (client, _) = await LoginAsync("suzuki@demo.local");
        var resp = await client.GetAsync("/api/print/list?period=fiscal&year=2026");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.StartsWith("application/json", resp.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ListPdf_AsTimeManager_ReturnsPdf()
    {
        var (client, _) = await LoginAsync("suzuki@demo.local");
        var resp = await client.GetAsync("/api/print/list?period=fiscal&year=2026&format=pdf");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("application/pdf", resp.Content.Headers.ContentType?.MediaType);
        var bytes = await resp.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 100);
        Assert.Equal((byte)'%', bytes[0]);
        Assert.Equal((byte)'P', bytes[1]);
        Assert.Equal((byte)'D', bytes[2]);
        Assert.Equal((byte)'F', bytes[3]);
    }

    [Fact]
    public async Task ListJson_AsApplicant_ScopedToSelf()
    {
        var (client, _) = await LoginAsync("yamada@demo.local");
        var resp = await client.GetAsync("/api/print/list?period=fiscal&year=2026");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var rows = doc.GetProperty("data").GetProperty("rows");
        foreach (var r in rows.EnumerateArray())
        {
            Assert.Equal("山田 太郎", r.GetProperty("applicantDisplayName").GetString());
        }
    }

    [Fact]
    public async Task ListJson_ApplicantSpecifyingOther_Returns403()
    {
        var (client, _) = await LoginAsync("yamada@demo.local");
        var (_, suzukiId) = await LoginAsync("suzuki@demo.local");
        var resp = await client.GetAsync($"/api/print/list?period=fiscal&year=2026&applicantId={suzukiId}");
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task FormJson_AsApplicant_OwnApp_ReturnsOk()
    {
        var (yamada, _) = await LoginAsync("yamada@demo.local");
        // 申請を作成（提出は不要、draft でも form は引ける）
        var createResp = await yamada.PostAsJsonAsync("/api/applications/leave", new
        {
            leaveType = "AnnualPaidLeave",
            takeUnit = "Day",
            dateFrom = "2026-05-10",
            dateTo = "2026-05-10",
        });
        var id = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        var resp = await yamada.GetAsync($"/api/print/form/{id}");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task FormPdf_AsApplicant_OwnApp_ReturnsPdf()
    {
        var (yamada, _) = await LoginAsync("yamada@demo.local");
        var createResp = await yamada.PostAsJsonAsync("/api/applications/leave", new
        {
            leaveType = "AnnualPaidLeave",
            takeUnit = "Day",
            dateFrom = "2026-05-10",
            dateTo = "2026-05-10",
        });
        var id = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        var resp = await yamada.GetAsync($"/api/print/form/{id}?format=pdf");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("application/pdf", resp.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task FormJson_NotFound_Returns404()
    {
        var (client, _) = await LoginAsync("suzuki@demo.local");
        var resp = await client.GetAsync($"/api/print/form/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }
}
