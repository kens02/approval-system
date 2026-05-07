using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApprovalSystem.IntegrationTests;

public class StatisticsEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public StatisticsEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient client, Guid userId)> LoginAsync(string email, string password = "Demo123!")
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
        var userId = doc.GetProperty("data").GetProperty("user").GetProperty("id").GetGuid();
        return (client, userId);
    }

    [Fact]
    public async Task Unauthenticated_Returns401()
    {
        var resp = await _factory.CreateClient().GetAsync("/api/statistics/leave");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task ApplicantGettingOwnStats_ReturnsOk()
    {
        var (yamada, _) = await LoginAsync("yamada@demo.local");
        var resp = await yamada.GetAsync("/api/statistics/leave?period=fiscal&year=2026");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var data = doc.GetProperty("data");
        Assert.NotNull(data.GetProperty("byMonth").EnumerateArray());
    }

    [Fact]
    public async Task ApplicantSpecifyingOtherUser_Returns403()
    {
        var (yamada, _) = await LoginAsync("yamada@demo.local");
        var (_, suzukiId) = await LoginAsync("suzuki@demo.local");

        var resp = await yamada.GetAsync($"/api/statistics/leave?period=fiscal&year=2026&userId={suzukiId}");
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task TimeManagerGettingAll_ReturnsOk()
    {
        var (suzuki, _) = await LoginAsync("suzuki@demo.local");
        var resp = await suzuki.GetAsync("/api/statistics/leave?period=fiscal&year=2026");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var byUser = doc.GetProperty("data").GetProperty("byUser");
        // 全社員（管理者含む3名）が見える
        Assert.True(byUser.GetArrayLength() >= 2);
    }

    [Fact]
    public async Task PeriodCalendar_ReturnsCalendarYearRange()
    {
        var (suzuki, _) = await LoginAsync("suzuki@demo.local");
        var resp = await suzuki.GetAsync("/api/statistics/leave?period=calendar&year=2026");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var period = doc.GetProperty("data").GetProperty("period");
        Assert.Equal("2026-01-01", period.GetProperty("from").GetString());
        Assert.Equal("2026-12-31", period.GetProperty("to").GetString());
    }
}
