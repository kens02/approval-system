using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApprovalSystem.IntegrationTests;

public class EmailLogsEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public EmailLogsEndpointTests(WebApplicationFactory<Program> factory)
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
        var resp = await c.GetAsync("/api/email-logs");
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task List_AsTimeManager_ReturnsLogs()
    {
        // 申請提出で EmailLogs にレコードが追加されることを期待
        var yamada = await LoginAsync("yamada@demo.local");
        var createResp = await yamada.PostAsJsonAsync("/api/applications/leave", new
        {
            leaveType = "AnnualPaidLeave",
            takeUnit = "Hour",
            dateFrom = "2026-05-10",
            dateTo = "2026-05-10",
            timeFrom = "09:00:00",
            timeTo = "10:00:00",
        });
        var id = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();
        await yamada.PostAsync($"/api/applications/{id}/submit", null);

        // BackgroundService が EmailLog 書込まで処理するのを待つ
        await Task.Delay(500);

        var suzuki = await LoginAsync("suzuki@demo.local");
        var resp = await suzuki.GetAsync("/api/email-logs");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(doc.GetProperty("data").GetArrayLength() >= 1);
    }

    [Fact]
    public async Task Resend_AccumulatesNewLog()
    {
        // 提出 → ログ確認 → 再送 → ログ件数増加
        var yamada = await LoginAsync("yamada@demo.local");
        var createResp = await yamada.PostAsJsonAsync("/api/applications/leave", new
        {
            leaveType = "AnnualPaidLeave",
            takeUnit = "Hour",
            dateFrom = "2026-05-10",
            dateTo = "2026-05-10",
            timeFrom = "09:00:00",
            timeTo = "10:00:00",
        });
        var id = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();
        await yamada.PostAsync($"/api/applications/{id}/submit", null);
        await Task.Delay(500);

        var suzuki = await LoginAsync("suzuki@demo.local");
        var listBefore = await suzuki.GetFromJsonAsync<JsonElement>(
            $"/api/email-logs?applicationId={id}");
        var beforeCount = listBefore.GetProperty("pagination").GetProperty("totalCount").GetInt32();
        Assert.True(beforeCount >= 1);

        // 最初のログ ID を取得
        var firstLogId = listBefore.GetProperty("data")[0].GetProperty("id").GetGuid();

        // 再送
        var resendResp = await suzuki.PostAsync($"/api/email-logs/{firstLogId}/resend", null);
        Assert.Equal(HttpStatusCode.Accepted, resendResp.StatusCode);
        await Task.Delay(500);

        var listAfter = await suzuki.GetFromJsonAsync<JsonElement>(
            $"/api/email-logs?applicationId={id}");
        var afterCount = listAfter.GetProperty("pagination").GetProperty("totalCount").GetInt32();
        Assert.True(afterCount > beforeCount, $"Expected more logs after resend (was {beforeCount}, now {afterCount})");
    }

    [Fact]
    public async Task Resend_AsApplicant_Returns403()
    {
        var yamada = await LoginAsync("yamada@demo.local");
        var resp = await yamada.PostAsync($"/api/email-logs/{Guid.NewGuid()}/resend", null);
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task Get_NotFound_Returns404()
    {
        var c = await LoginAsync("suzuki@demo.local");
        var resp = await c.GetAsync($"/api/email-logs/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }
}
