using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApprovalSystem.IntegrationTests;

public class ApplicationsEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApplicationsEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient client, string token)> LoginAsync(string email = "yamada@demo.local", string password = "Demo123!")
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = "demo",
            email,
            password,
        });
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var token = doc.GetProperty("data").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, token);
    }

    private static object HourLeavePayload() => new
    {
        leaveType = "AnnualPaidLeave",
        takeUnit = "Hour",
        dateFrom = "2026-05-10",
        dateTo = "2026-05-10",
        timeFrom = "09:00:00",
        timeTo = "11:00:00",
        reason = "私用",
    };

    [Fact]
    public async Task UnauthenticatedRequest_Returns401()
    {
        var resp = await _factory.CreateClient().GetAsync("/api/applications");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task CreateAndSubmit_Flow_Succeeds()
    {
        var (client, _) = await LoginAsync();

        var createResp = await client.PostAsJsonAsync("/api/applications/leave", HourLeavePayload());
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("data").GetProperty("id").GetGuid();

        var submitResp = await client.PostAsync($"/api/applications/{id}/submit", null);
        Assert.Equal(HttpStatusCode.OK, submitResp.StatusCode);
        var submitted = await submitResp.Content.ReadFromJsonAsync<JsonElement>();
        var number = submitted.GetProperty("data").GetProperty("applicationNumber").GetString();
        Assert.Matches(@"^\d{4}-\d{2}-\d{4}$", number);

        var listResp = await client.GetAsync("/api/applications");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var list = await listResp.Content.ReadFromJsonAsync<JsonElement>();
        var items = list.GetProperty("data");
        Assert.True(items.GetArrayLength() >= 1);

        var detailResp = await client.GetAsync($"/api/applications/{id}");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);
        var detail = await detailResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("InProgress", detail.GetProperty("data").GetProperty("status").GetString());
    }

    [Fact]
    public async Task CreateLeave_BadInput_Returns400()
    {
        var (client, _) = await LoginAsync();
        var resp = await client.PostAsJsonAsync("/api/applications/leave", new
        {
            leaveType = "AnnualPaidLeave",
            takeUnit = "Hour",
            dateFrom = "2026-05-10",
            dateTo = "2026-05-11", // 別日 → 違反
            timeFrom = "09:00:00",
            timeTo = "11:00:00",
        });
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task CancelDraft_ReturnsNoContent_AndHidesFromList()
    {
        var (client, _) = await LoginAsync();
        var createResp = await client.PostAsJsonAsync("/api/applications/leave", HourLeavePayload());
        var id = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        var cancelResp = await client.DeleteAsync($"/api/applications/{id}");
        Assert.Equal(HttpStatusCode.NoContent, cancelResp.StatusCode);

        var detailResp = await client.GetAsync($"/api/applications/{id}");
        // ソフトデリートにより一覧/詳細から除外される
        Assert.Equal(HttpStatusCode.NotFound, detailResp.StatusCode);
    }

    [Fact]
    public async Task SubmitDraft_Twice_ReturnsConflict()
    {
        var (client, _) = await LoginAsync();
        var createResp = await client.PostAsJsonAsync("/api/applications/leave", HourLeavePayload());
        var id = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        var first = await client.PostAsync($"/api/applications/{id}/submit", null);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await client.PostAsync($"/api/applications/{id}/submit", null);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task SubmitWithoutRoute_ReturnsConflict()
    {
        // 鈴木さんはルートが設定されていない申請者ロールでも提出可能だがルート未登録
        var (client, _) = await LoginAsync(email: "suzuki@demo.local");
        var createResp = await client.PostAsJsonAsync("/api/applications/leave", HourLeavePayload());
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var id = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        var submitResp = await client.PostAsync($"/api/applications/{id}/submit", null);
        Assert.Equal(HttpStatusCode.Conflict, submitResp.StatusCode);
    }
}
