import { apiRequest } from "./client";
import { DataResponse, PagedResponse } from "./types";

export type EmailSendStatus = "Success" | "Failed";
export type EmailEventType =
  | "Submitted"
  | "StepApproved"
  | "Rejected"
  | "Decided"
  | "Closed"
  | "Cancelled";

export interface EmailLogListItem {
  id: string;
  applicationId: string | null;
  applicationNumber: string | null;
  eventType: EmailEventType;
  toEmail: string;
  subject: string;
  sentAt: string;
  status: EmailSendStatus;
}

export interface EmailLogDetail extends EmailLogListItem {
  errorMessage: string | null;
}

export interface ListEmailLogsParams {
  status?: EmailSendStatus;
  dateFrom?: string;
  dateTo?: string;
  applicationId?: string;
  page?: number;
  pageSize?: number;
}

export async function listEmailLogs(params: ListEmailLogsParams = {}): Promise<PagedResponse<EmailLogListItem>> {
  return apiRequest<PagedResponse<EmailLogListItem>>("/api/email-logs", {
    query: {
      status: params.status,
      dateFrom: params.dateFrom,
      dateTo: params.dateTo,
      applicationId: params.applicationId,
      page: params.page,
      pageSize: params.pageSize,
    },
  });
}

export async function getEmailLog(id: string): Promise<EmailLogDetail> {
  const res = await apiRequest<DataResponse<EmailLogDetail>>(`/api/email-logs/${id}`);
  return res.data;
}

export async function resendEmailLog(id: string): Promise<void> {
  await apiRequest<void>(`/api/email-logs/${id}/resend`, { method: "POST" });
}
