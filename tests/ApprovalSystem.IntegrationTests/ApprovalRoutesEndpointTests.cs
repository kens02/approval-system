using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApprovalSystem.IntegrationTests;

public class ApprovalRoutesEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApprovalRoutesEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient client, Guid userId, bool isAdmin)> LoginAsync(string email)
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
        var roles = data.GetProperty("user").GetProperty("roles").EnumerateArray()
            .Select(r => r.GetString()).ToList();
        return (client, userId, roles.Contains("TimeManager"));
    }

    [Fact]
    public async Task List_AsApplicant_Returns403()
    {
        var (c, _, _) = await LoginAsync("yamada@demo.local");
        var resp = await c.GetAsync("/api/approval-routes");
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task List_AsTimeManager_ReturnsRoutes()
    {
        var (c, _, _) = await LoginAsync("suzuki@demo.local");
        var resp = await c.GetAsync("/api/approval-routes");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(doc.GetProperty("data").GetArrayLength() >= 1);
    }

    [Fact]
    public async Task Create_DuplicateApplicant_Returns409()
    {
        var (admin, _, _) = await LoginAsync("suzuki@demo.local");
        var (_, yamadaId, _) = await LoginAsync("yamada@demo.local");
        var (_, suzukiId, _) = await LoginAsync("suzuki@demo.local");

        var resp = await admin.PostAsJsonAsync("/api/approval-routes", new
        {
            name = "重複ルート",
            applicantUserId = yamadaId,
            steps = new[]
            {
                new { stepOrder = 1, stepType = "Decision", assigneeUserId = suzukiId },
            },
        });
        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
    }

    [Fact]
    public async Task FullCycle_CreateForNewApplicant_UpdateAndDelete()
    {
        var (admin, _, _) = await LoginAsync("suzuki@demo.local");
        var (_, suzukiId, _) = await LoginAsync("suzuki@demo.local");

        // 新しい申請者を作成（既存の重複を避ける）
        var newEmail = $"target-{Guid.NewGuid():N}@demo.local";
        var createUserResp = await admin.PostAsJsonAsync("/api/users", new
        {
            nameLast = "対象",
            nameFirst = "者",
            displayName = "対象 者",
            email = newEmail,
            department = (string?)null,
            roles = new[] { "Applicant" },
            password = "InitPass1!",
        });
        createUserResp.EnsureSuccessStatusCode();
        var newApplicantId = (await createUserResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        // 作成
        var createResp = await admin.PostAsJsonAsync("/api/approval-routes", new
        {
            name = "新規ルート",
            applicantUserId = newApplicantId,
            steps = new[]
            {
                new { stepOrder = 1, stepType = "Approval", assigneeUserId = suzukiId },
                new { stepOrder = 2, stepType = "Decision", assigneeUserId = suzukiId },
            },
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var routeId = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        // 詳細
        var detailResp = await admin.GetAsync($"/api/approval-routes/{routeId}");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);

        // 更新（1ステップに圧縮）
        var updateResp = await admin.PutAsJsonAsync($"/api/approval-routes/{routeId}", new
        {
            name = "更新ルート",
            applicantUserId = newApplicantId,
            steps = new[]
            {
                new { stepOrder = 1, stepType = "Decision", assigneeUserId = suzukiId },
            },
        });
        Assert.Equal(HttpStatusCode.NoContent, updateResp.StatusCode);

        // 削除
        var delResp = await admin.DeleteAsync($"/api/approval-routes/{routeId}");
        Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutDecisionStep_Returns400()
    {
        var (admin, _, _) = await LoginAsync("suzuki@demo.local");
        var (_, suzukiId, _) = await LoginAsync("suzuki@demo.local");

        // 新規ユーザーを用意
        var unique = $"x-{Guid.NewGuid():N}@demo.local";
        var u = await admin.PostAsJsonAsync("/api/users", new
        {
            nameLast = "X", nameFirst = "Y", displayName = "X Y",
            email = unique, department = (string?)null,
            roles = new[] { "Applicant" }, password = "InitPass1!",
        });
        var newId = (await u.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        var resp = await admin.PostAsJsonAsync("/api/approval-routes", new
        {
            name = "Decision なしルート",
            applicantUserId = newId,
            steps = new[]
            {
                new { stepOrder = 1, stepType = "Approval", assigneeUserId = suzukiId },
            },
        });
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }
}
