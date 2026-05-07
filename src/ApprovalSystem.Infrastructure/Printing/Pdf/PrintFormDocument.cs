using ApprovalSystem.Application.Printing.Dtos;
using ApprovalSystem.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ApprovalSystem.Infrastructure.Printing.Pdf;

internal static class PrintFormDocument
{
    public static byte[] Generate(PrintFormData data)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(s => s.FontSize(10));

                page.Header().Column(c =>
                {
                    c.Item().Row(r =>
                    {
                        r.RelativeItem().Text(data.TenantName).FontSize(12);
                        r.RelativeItem().AlignRight().Text(t =>
                        {
                            t.Span("申請番号: ").FontSize(10);
                            t.Span(data.ApplicationNumber).FontSize(11).Bold();
                        });
                    });
                    c.Item().PaddingTop(4).AlignCenter().Text("休 暇 申 請 書").FontSize(18).Bold();
                    c.Item().PaddingTop(4).LineHorizontal(0.8f);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(8);
                    col.Item().Element(e => RenderApplicantSection(e, data));
                    col.Item().Element(e => RenderLeaveSection(e, data));
                    col.Item().Element(e => RenderRouteSection(e, data));
                    col.Item().Element(e => RenderDecisionSection(e, data));
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span($"出力日: {DateTime.UtcNow.ToLocalTime():yyyy-MM-dd HH:mm}  ").FontSize(8);
                    t.Span("Page ").FontSize(8);
                    t.CurrentPageNumber().FontSize(8);
                    t.Span(" / ").FontSize(8);
                    t.TotalPages().FontSize(8);
                });
            });
        }).GeneratePdf();
    }

    private static void RenderApplicantSection(IContainer container, PrintFormData data)
    {
        container.Column(col =>
        {
            col.Item().Text("■ 申請者").Bold();
            col.Item().PaddingTop(2).Border(0.5f).Padding(8).Column(c =>
            {
                c.Item().Row(r =>
                {
                    r.ConstantItem(80).Text("氏名:");
                    r.RelativeItem().Text(data.Applicant.DisplayName);
                });
                c.Item().PaddingTop(2).Row(r =>
                {
                    r.ConstantItem(80).Text("所属:");
                    r.RelativeItem().Text(data.Applicant.Department ?? "-");
                });
                c.Item().PaddingTop(2).Row(r =>
                {
                    r.ConstantItem(80).Text("メール:");
                    r.RelativeItem().Text(data.Applicant.Email);
                });
            });
        });
    }

    private static void RenderLeaveSection(IContainer container, PrintFormData data)
    {
        container.Column(col =>
        {
            col.Item().Text("■ 申請内容").Bold();
            col.Item().PaddingTop(2).Border(0.5f).Padding(8).Column(c =>
            {
                if (data.Leave is null)
                {
                    c.Item().Text("（休暇情報なし）");
                    return;
                }
                c.Item().Row(r =>
                {
                    r.ConstantItem(80).Text("休暇区分:");
                    r.RelativeItem().Text(data.Leave.LeaveType.ToString());
                });
                c.Item().PaddingTop(2).Row(r =>
                {
                    r.ConstantItem(80).Text("取得単位:");
                    r.RelativeItem().Text(data.Leave.TakeUnit == TakeUnit.Hour ? "時間" : "日");
                });
                c.Item().PaddingTop(2).Row(r =>
                {
                    r.ConstantItem(80).Text("期間:");
                    var range = data.Leave.DateFrom == data.Leave.DateTo
                        ? data.Leave.DateFrom.ToString("yyyy-MM-dd")
                        : $"{data.Leave.DateFrom:yyyy-MM-dd} 〜 {data.Leave.DateTo:yyyy-MM-dd}";
                    r.RelativeItem().Text(range);
                });
                if (data.Leave.TakeUnit == TakeUnit.Hour)
                {
                    c.Item().PaddingTop(2).Row(r =>
                    {
                        r.ConstantItem(80).Text("時刻:");
                        r.RelativeItem().Text($"{data.Leave.TimeFrom:HH:mm} 〜 {data.Leave.TimeTo:HH:mm}");
                    });
                }
                c.Item().PaddingTop(2).Row(r =>
                {
                    r.ConstantItem(80).Text("合計:");
                    r.RelativeItem().Text($"{data.Leave.TotalMinutes} 分 ({data.Leave.TotalDays} 日換算)");
                });
                c.Item().PaddingTop(4).Row(r =>
                {
                    r.ConstantItem(80).Text("理由:");
                    r.RelativeItem().Text(data.Leave.Reason ?? "-");
                });
                c.Item().PaddingTop(2).Row(r =>
                {
                    r.ConstantItem(80).Text("備考:");
                    r.RelativeItem().Text(data.Leave.Remarks ?? "-");
                });
            });
        });
    }

    private static void RenderRouteSection(IContainer container, PrintFormData data)
    {
        container.Column(col =>
        {
            col.Item().Text("■ 承認フロー").Bold();
            col.Item().PaddingTop(2).Table(t =>
            {
                t.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(40);     // step
                    c.ConstantColumn(80);     // type
                    c.RelativeColumn();       // assignee
                    c.ConstantColumn(80);     // status
                    c.ConstantColumn(110);    // actionAt
                    c.ConstantColumn(60);     // 印鑑欄
                });
                t.Header(h =>
                {
                    HeaderCell(h.Cell(), "Step");
                    HeaderCell(h.Cell(), "種別");
                    HeaderCell(h.Cell(), "担当者");
                    HeaderCell(h.Cell(), "状態");
                    HeaderCell(h.Cell(), "実行日時");
                    HeaderCell(h.Cell(), "印");
                });
                if (data.Route.Count == 0)
                {
                    t.Cell().ColumnSpan(6).Border(0.3f).Padding(8).AlignCenter().Text("（ルート未登録）");
                }
                foreach (var s in data.Route)
                {
                    Cell(t.Cell(), s.StepOrder.ToString());
                    Cell(t.Cell(), s.StepType.ToString());
                    Cell(t.Cell(), $"{s.AssigneeDisplayName}{(s.IsProxy ? " (代行)" : "")}");
                    Cell(t.Cell(), s.Status);
                    Cell(t.Cell(), s.ActionAt.HasValue
                        ? s.ActionAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : "-");
                    Cell(t.Cell(), "");  // 印鑑欄 (空白)
                }
            });
        });
    }

    private static void RenderDecisionSection(IContainer container, PrintFormData data)
    {
        container.Column(col =>
        {
            col.Item().Text("■ 決裁・クローズ").Bold();
            col.Item().PaddingTop(2).Border(0.5f).Padding(8).Row(r =>
            {
                r.RelativeItem().Column(c =>
                {
                    c.Item().Text("決裁者");
                    c.Item().PaddingTop(2).Text(data.Decision.DecidedBy ?? "-").FontSize(11);
                    c.Item().PaddingTop(2).Text(
                        data.Decision.DecidedAt.HasValue
                            ? data.Decision.DecidedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                            : "-").FontSize(8);
                });
                r.RelativeItem().Column(c =>
                {
                    c.Item().Text("クローズ");
                    c.Item().PaddingTop(2).Text(data.Decision.ClosedBy ?? "-").FontSize(11);
                    c.Item().PaddingTop(2).Text(
                        data.Decision.ClosedAt.HasValue
                            ? data.Decision.ClosedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                            : "-").FontSize(8);
                });
            });
        });
    }

    private static void HeaderCell(IContainer container, string text)
    {
        container.Border(0.5f).Background(Colors.Grey.Lighten3).Padding(3).Text(text).Bold().FontSize(9);
    }

    private static void Cell(IContainer container, string text)
    {
        container.Border(0.3f).Padding(3).Text(text).FontSize(9);
    }
}
