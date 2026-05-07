using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApprovalSystem.IntegrationTests;

// 提出 → 承認 → 決裁 → クローズの流れで EmailLogs に各イベント分が積まれることを確認する。
// DevEmailSender が常に Success を返すため、status="Success" のレコードが入る。
public class EmailNotificationFlowTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public EmailNotificationFlowTests(WebApplicationFactory<Program> factory)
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

    private async Task<int> CountEmailLogsAsync(Guid applicationId)
    {
        // 単純に複数回トライ、合計 2 秒待機
        // 既存 LeaveBalances の更新ハンドリングでは ITenantContext が必要なため、
        // ここでは Application 直接ではなく、HTTP 越しに何らかのエンドポイントが
        // 提供されない時点では、サービスから直に DbContext を取って数える簡易ヘルパが必要
        // → factory.Services.CreateScope() で DbContext を直接アクセスする
        for (var i = 0; i < 20; i++)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<
                ApprovalSystem.Infrastructure.Persistence.ApprovalDbContext>();
            var count = await db.EmailLogs.IgnoreQueryFilters()
                .CountAsync(l => l.ApplicationId == applicationId);
            if (count > 0) return count;
            await Task.Delay(100);
        }
        return 0;
    }

    private static object HourLeavePayload() => new
    {
        leaveType = "AnnualPaidLeave",
        takeUnit = "Hour",
        dateFrom = "2026-05-10",
        dateTo = "2026-05-10",
        timeFrom = "09:00:00",
        timeTo = "10:00:00",
    };

    [Fact]
    public async Task SubmitFlow_LeavesEmailLogEntries()
    {
        var yamada = await LoginAsync("yamada@demo.local");
        var createResp = await yamada.PostAsJsonAsync("/api/applications/leave", HourLeavePayload());
        var id = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();

        var submitResp = await yamada.PostAsync($"/api/applications/{id}/submit", null);
        submitResp.EnsureSuccessStatusCode();

        var count = await CountEmailLogsAsync(id);
        Assert.True(count >= 1, $"EmailLogs should be at least 1, was {count}");
    }

    [Fact]
    public async Task ApproveDecideClose_AccumulatesMoreEmailLogs()
    {
        var yamada = await LoginAsync("yamada@demo.local");
        var suzuki = await LoginAsync("suzuki@demo.local");

        var createResp = await yamada.PostAsJsonAsync("/api/applications/leave", HourLeavePayload());
        var id = (await createResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("data").GetProperty("id").GetGuid();
        await yamada.PostAsync($"/api/applications/{id}/submit", null);

        // 提出後 → 承認 → 決裁 → クローズ
        await suzuki.PostAsJsonAsync($"/api/applications/{id}/approve", new { comment = "OK" });
        await suzuki.PostAsJsonAsync($"/api/applications/{id}/decide", new { comment = "" });
        await suzuki.PostAsync($"/api/applications/{id}/close", null);

        // submitted, step_approved, decided, closed の 4 イベント分（決裁は申請者+TimeManagerで複数件）
        // 最低 4 件以上溜まることを確認
        var count = await CountEmailLogsAsync(id);
        Assert.True(count >= 4, $"EmailLogs should be at least 4, was {count}");
    }
}
