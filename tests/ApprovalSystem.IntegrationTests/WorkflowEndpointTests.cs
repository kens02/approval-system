using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApprovalSystem.IntegrationTests;

public class WorkflowEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public WorkflowEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> LoginAsync(string email, string password = "Demo123!")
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
        return client;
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

    private async Task<Guid> CreateAndSubmitAsync(HttpClient applicantClient)
    {
        var createResp = await applicantClient.PostAsJsonAsync("/api/applications/leave", HourLeavePayload());
        createResp.EnsureSuccessStatusCode();
        var id = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        var submitResp = await applicantClient.PostAsync($"/api/applications/{id}/submit", null);
        submitResp.EnsureSuccessStatusCode();
        return id;
    }

    [Fact]
    public async Task FullCycle_Approve_Decide_Close()
    {
        var yamada = await LoginAsync("yamada@demo.local");
        var suzuki = await LoginAsync("suzuki@demo.local");

        var id = await CreateAndSubmitAsync(yamada);

        // step 1: 鈴木が承認
        var approveResp = await suzuki.PostAsJsonAsync($"/api/applications/{id}/approve", new { comment = "OK" });
        Assert.Equal(HttpStatusCode.NoContent, approveResp.StatusCode);

        // step 2: 鈴木が決裁
        var decideResp = await suzuki.PostAsJsonAsync($"/api/applications/{id}/decide", new { comment = "" });
        Assert.Equal(HttpStatusCode.NoContent, decideResp.StatusCode);

        var detailAfterDecide = await yamada.GetFromJsonAsync<JsonElement>($"/api/applications/{id}");
        Assert.Equal("Decided", detailAfterDecide.GetProperty("data").GetProperty("status").GetString());

        // クローズ: 鈴木は TimeManager 権限を持つ
        var closeResp = await suzuki.PostAsync($"/api/applications/{id}/close", null);
        Assert.Equal(HttpStatusCode.OK, closeResp.StatusCode);
        var closeBody = await closeResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Closed", closeBody.GetProperty("data").GetProperty("status").GetString());

        var detailAfterClose = await yamada.GetFromJsonAsync<JsonElement>($"/api/applications/{id}");
        Assert.Equal("Closed", detailAfterClose.GetProperty("data").GetProperty("status").GetString());
    }

    [Fact]
    public async Task Approve_ByNonAssignee_Returns403()
    {
        var yamada = await LoginAsync("yamada@demo.local");
        var id = await CreateAndSubmitAsync(yamada);

        // 山田自身が自分の申請を承認しようとする（担当外）
        var resp = await yamada.PostAsJsonAsync($"/api/applications/{id}/approve", new { comment = "self" });
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task Reject_WithoutComment_Returns400()
    {
        var yamada = await LoginAsync("yamada@demo.local");
        var suzuki = await LoginAsync("suzuki@demo.local");
        var id = await CreateAndSubmitAsync(yamada);

        var resp = await suzuki.PostAsJsonAsync($"/api/applications/{id}/reject", new { comment = "" });
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task Reject_CreatesNewDraftWithParentLink()
    {
        var yamada = await LoginAsync("yamada@demo.local");
        var suzuki = await LoginAsync("suzuki@demo.local");
        var id = await CreateAndSubmitAsync(yamada);

        var resp = await suzuki.PostAsJsonAsync($"/api/applications/{id}/reject", new { comment = "理由が不明確" });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var newId = body.GetProperty("data").GetProperty("newApplicationId").GetGuid();

        // 新申請は draft で parent 連結されている
        var detail = await yamada.GetFromJsonAsync<JsonElement>($"/api/applications/{newId}");
        Assert.Equal("Draft", detail.GetProperty("data").GetProperty("status").GetString());
        Assert.Equal(id, detail.GetProperty("data").GetProperty("parentApplicationId").GetGuid());

        // 元申請はソフトデリートで一覧/詳細から見えなくなる
        var oldResp = await yamada.GetAsync($"/api/applications/{id}");
        Assert.Equal(HttpStatusCode.NotFound, oldResp.StatusCode);
    }

    [Fact]
    public async Task Close_BeforeDecided_Returns409()
    {
        var yamada = await LoginAsync("yamada@demo.local");
        var suzuki = await LoginAsync("suzuki@demo.local");
        var id = await CreateAndSubmitAsync(yamada);

        var resp = await suzuki.PostAsync($"/api/applications/{id}/close", null);
        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
    }

    [Fact]
    public async Task Close_ByNonTimeManager_Returns403()
    {
        var yamada = await LoginAsync("yamada@demo.local");
        var suzuki = await LoginAsync("suzuki@demo.local");
        var id = await CreateAndSubmitAsync(yamada);

        // 鈴木が承認・決裁を完了して decided にする
        await suzuki.PostAsJsonAsync($"/api/applications/{id}/approve", new { comment = "OK" });
        await suzuki.PostAsJsonAsync($"/api/applications/{id}/decide", new { comment = "" });

        // 山田は TimeManager / SystemAdmin ではない → 403
        var resp = await yamada.PostAsync($"/api/applications/{id}/close", null);
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }
}
