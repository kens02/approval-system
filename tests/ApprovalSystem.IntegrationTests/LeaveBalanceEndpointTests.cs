using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApprovalSystem.IntegrationTests;

public class LeaveBalanceEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public LeaveBalanceEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient client, Guid userId)> LoginAsync(string email)
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenantCode = "demo",
            email,
            password = "Demo123!",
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
    public async Task Get_OwnBalance_ReturnsExpectedShape()
    {
        var (client, userId) = await LoginAsync("yamada@demo.local");
        var resp = await client.GetAsync($"/api/leave-balance/{userId}?asOf=2026-04-01");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var data = doc.GetProperty("data");
        Assert.Equal(userId, data.GetProperty("userId").GetGuid());
        Assert.Equal(2026, data.GetProperty("fiscalYear").GetInt32());
        Assert.True(data.TryGetProperty("remainingDays", out _));
        Assert.True(data.TryGetProperty("remainingMinutes", out _));
    }

    [Fact]
    public async Task Get_OtherUserBalance_AsApplicant_Returns403()
    {
        var (yamada, _) = await LoginAsync("yamada@demo.local");
        var (_, suzukiId) = await LoginAsync("suzuki@demo.local");

        var resp = await yamada.GetAsync($"/api/leave-balance/{suzukiId}");
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task Get_OtherUserBalance_AsTimeManager_ReturnsOk()
    {
        var (suzuki, _) = await LoginAsync("suzuki@demo.local");
        var (_, yamadaId) = await LoginAsync("yamada@demo.local");

        var resp = await suzuki.GetAsync($"/api/leave-balance/{yamadaId}");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task Update_AsTimeManager_PersistsAndIsReflectedInGet()
    {
        var (suzuki, _) = await LoginAsync("suzuki@demo.local");
        var (_, yamadaId) = await LoginAsync("yamada@demo.local");

        // 月次バランス登録: 2026/4 に繰越 12.0 + 付与 2.0
        var put = await suzuki.PutAsJsonAsync($"/api/leave-balance/{yamadaId}", new
        {
            balanceYear = 2026,
            balanceMonth = 4,
            carryOverDays = 12.0,
            grantedDays = 2.0,
        });
        Assert.Equal(HttpStatusCode.NoContent, put.StatusCode);

        // 取得 (asOf=2026-04-30 で FY 2026 の集計対象)
        var get = await suzuki.GetAsync($"/api/leave-balance/{yamadaId}?asOf=2026-04-30");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var data = (await get.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(2026, data.GetProperty("fiscalYear").GetInt32());
        Assert.Equal(12.0m, data.GetProperty("carriedOverDays").GetDecimal());
        Assert.Equal(2.0m, data.GetProperty("grantedDaysYTD").GetDecimal());
        Assert.Equal(14.0m, data.GetProperty("remainingDays").GetDecimal());
    }

    [Fact]
    public async Task Update_AsApplicant_Returns403()
    {
        var (yamada, yamadaId) = await LoginAsync("yamada@demo.local");
        var resp = await yamada.PutAsJsonAsync($"/api/leave-balance/{yamadaId}", new
        {
            balanceYear = 2026,
            balanceMonth = 4,
            carryOverDays = 0.0,
            grantedDays = 5.0,
        });
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task Update_InvalidMonth_Returns400()
    {
        var (suzuki, _) = await LoginAsync("suzuki@demo.local");
        var (_, yamadaId) = await LoginAsync("yamada@demo.local");
        var resp = await suzuki.PutAsJsonAsync($"/api/leave-balance/{yamadaId}", new
        {
            balanceYear = 2026,
            balanceMonth = 13,
            carryOverDays = 0.0,
            grantedDays = 0.0,
        });
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }
}
