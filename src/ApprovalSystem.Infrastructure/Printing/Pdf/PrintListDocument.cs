using ApprovalSystem.Application.Printing.Dtos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ApprovalSystem.Infrastructure.Printing.Pdf;

internal static class PrintListDocument
{
    public static byte[] Generate(PrintListData data)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(20);
                page.DefaultTextStyle(s => s.FontSize(9));

                page.Header().Element(e => RenderHeader(e, data.Header));
                page.Content().Element(e => RenderTable(e, data.Rows));
                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("Page ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static void RenderHeader(IContainer container, PrintListHeader header)
    {
        container.Column(col =>
        {
            col.Item().Row(r =>
            {
                r.RelativeItem().Text(header.TenantName).FontSize(12).Bold();
                r.ConstantItem(180).AlignRight().Text(
                    $"出力: {header.GeneratedAt.ToLocalTime():yyyy-MM-dd HH:mm}").FontSize(9);
            });
            if (header.PeriodFrom.HasValue && header.PeriodTo.HasValue)
            {
                col.Item().PaddingTop(2).Text(
                    $"期間: {header.PeriodFrom:yyyy-MM-dd} 〜 {header.PeriodTo:yyyy-MM-dd}").FontSize(9);
            }
            col.Item().PaddingTop(4).LineHorizontal(0.5f);
        });
    }

    private static void RenderTable(IContainer container, IReadOnlyList<PrintListRow> rows)
    {
        container.PaddingVertical(8).Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(2);  // 申請番号
                c.RelativeColumn(2);  // 申請者
                c.RelativeColumn(2);  // 部署
                c.RelativeColumn(3);  // 期間
                c.RelativeColumn(1);  // 日数
                c.RelativeColumn(2);  // ステータス
                c.RelativeColumn(2);  // 提出日
                c.RelativeColumn(2);  // 決裁日
            });

            // ヘッダ
            table.Header(h =>
            {
                HeaderCell(h.Cell(), "申請番号");
                HeaderCell(h.Cell(), "申請者");
                HeaderCell(h.Cell(), "部署");
                HeaderCell(h.Cell(), "期間");
                HeaderCell(h.Cell(), "日数");
                HeaderCell(h.Cell(), "ステータス");
                HeaderCell(h.Cell(), "提出日");
                HeaderCell(h.Cell(), "決裁日");
            });

            foreach (var row in rows)
            {
                Cell(table.Cell(), row.ApplicationNumber);
                Cell(table.Cell(), row.ApplicantDisplayName);
                Cell(table.Cell(), row.Department ?? "-");
                Cell(table.Cell(), FormatDateRange(row.DateFrom, row.DateTo));
                Cell(table.Cell(), row.TotalDays.ToString("0.00"));
                Cell(table.Cell(), row.Status.ToString());
                Cell(table.Cell(), row.SubmittedAt.HasValue ? row.SubmittedAt.Value.ToLocalTime().ToString("yyyy-MM-dd") : "-");
                Cell(table.Cell(), row.DecidedAt.HasValue ? row.DecidedAt.Value.ToLocalTime().ToString("yyyy-MM-dd") : "-");
            }
        });
    }

    private static void Cell(IContainer container, string text)
    {
        container.Border(0.3f).Padding(3).Text(text).FontSize(8.5f);
    }

    private static void HeaderCell(IContainer container, string text)
    {
        container.Border(0.3f).Background(Colors.Grey.Lighten3).Padding(3).Text(text).Bold().FontSize(9);
    }

    private static string FormatDateRange(DateOnly? from, DateOnly? to)
    {
        if (!from.HasValue || !to.HasValue) return "-";
        if (from == to) return from.Value.ToString("yyyy-MM-dd");
        return $"{from:yyyy-MM-dd} 〜 {to:yyyy-MM-dd}";
    }
}
