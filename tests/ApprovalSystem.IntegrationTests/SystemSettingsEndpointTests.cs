using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApprovalSystem.IntegrationTests;

public class SystemSettingsEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public SystemSettingsEndpointTests(WebApplicationFactory<Program> factory)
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
    public async Task Get_ReturnsSettings_ForAuthenticated()
    {
        var c = await LoginAsync("yamada@demo.local");
        var resp = await c.GetAsync("/api/system-settings");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var data = doc.GetProperty("data");
        Assert.True(data.GetProperty("workMinutesPerDay").GetInt32() > 0);
    }

    [Fact]
    public async Task Update_AsApplicant_Returns403()
    {
        var c = await LoginAsync("yamada@demo.local");
        var resp = await c.PutAsJsonAsync("/api/system-settings", new
        {
            monthlyGrantDays = 2,
            maxCarryoverDays = 30,
            workMinutesPerDay = 465,
            fiscalYearStartMonth = 4,
        });
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task Update_AsTimeManager_PersistsAndIsReflectedInGet()
    {
        var c = await LoginAsync("suzuki@demo.local");
        var put = await c.PutAsJsonAsync("/api/system-settings", new
        {
            monthlyGrantDays = 2.5,
            maxCarryoverDays = 35,
            workMinutesPerDay = 480,
            fiscalYearStartMonth = 4,
        });
        Assert.Equal(HttpStatusCode.NoContent, put.StatusCode);

        var get = await c.GetAsync("/api/system-settings");
        var data = (await get.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(480, data.GetProperty("workMinutesPerDay").GetInt32());
        Assert.Equal(2.5m, data.GetProperty("monthlyGrantDays").GetDecimal());
    }

    [Fact]
    public async Task Update_InvalidFiscalMonth_Returns400()
    {
        var c = await LoginAsync("suzuki@demo.local");
        var resp = await c.PutAsJsonAsync("/api/system-settings", new
        {
            monthlyGrantDays = 2,
            maxCarryoverDays = 30,
            workMinutesPerDay = 465,
            fiscalYearStartMonth = 13,
        });
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }
}
