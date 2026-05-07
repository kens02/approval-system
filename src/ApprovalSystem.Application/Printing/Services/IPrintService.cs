using ApprovalSystem.Application.Printing.Dtos;

namespace ApprovalSystem.Application.Printing.Services;

public interface IPrintService
{
    Task<PrintListData> GetListDataAsync(PrintListQuery query, CancellationToken ct = default);
    Task<byte[]> GetListPdfAsync(PrintListQuery query, CancellationToken ct = default);

    Task<PrintFormData> GetFormDataAsync(Guid applicationId, CancellationToken ct = default);
    Task<byte[]> GetFormPdfAsync(Guid applicationId, CancellationToken ct = default);
}
