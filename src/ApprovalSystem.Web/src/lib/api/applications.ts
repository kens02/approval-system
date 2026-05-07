import { apiRequest } from "./client";
import {
  ApplicationDetail,
  ApplicationListItem,
  ApplicationStatus,
  DataResponse,
  PagedResponse,
} from "./types";

export interface ListApplicationsParams {
  status?: ApplicationStatus;
  applicantId?: string;
  page?: number;
  pageSize?: number;
}

export interface LeaveApplicationPayload {
  leaveType: "AnnualPaidLeave";
  takeUnit: "Hour" | "Day";
  dateFrom: string;       // yyyy-mm-dd
  dateTo: string;
  timeFrom?: string;      // HH:mm:ss
  timeTo?: string;
  reason?: string;
  remarks?: string;
}

export async function listApplications(
  params: ListApplicationsParams = {},
): Promise<PagedResponse<ApplicationListItem>> {
  return apiRequest<PagedResponse<ApplicationListItem>>("/api/applications", {
    query: {
      status: params.status,
      applicantId: params.applicantId,
      page: params.page,
      pageSize: params.pageSize,
    },
  });
}

export async function getApplication(id: string): Promise<ApplicationDetail> {
  const res = await apiRequest<DataResponse<ApplicationDetail>>(`/api/applications/${id}`);
  return res.data;
}

export async function createLeaveApplication(payload: LeaveApplicationPayload): Promise<{ id: string }> {
  const res = await apiRequest<DataResponse<{ id: string }>>("/api/applications/leave", {
    method: "POST",
    body: payload,
  });
  return res.data;
}

export async function updateLeaveApplication(id: string, payload: LeaveApplicationPayload): Promise<void> {
  await apiRequest<void>(`/api/applications/${id}`, {
    method: "PUT",
    body: payload,
  });
}

export async function cancelApplication(id: string): Promise<void> {
  await apiRequest<void>(`/api/applications/${id}`, { method: "DELETE" });
}

export async function submitApplication(id: string): Promise<{ applicationNumber: string; status: string }> {
  const res = await apiRequest<DataResponse<{ applicationNumber: string; status: string }>>(
    `/api/applications/${id}/submit`,
    { method: "POST" },
  );
  return res.data;
}

export async function approveApplication(id: string, comment?: string): Promise<void> {
  await apiRequest<void>(`/api/applications/${id}/approve`, {
    method: "POST",
    body: { comment: comment ?? "" },
  });
}

export async function rejectApplication(id: string, comment: string): Promise<{ newApplicationId: string; newApplicationNumber: string }> {
  const res = await apiRequest<DataResponse<{ newApplicationId: string; newApplicationNumber: string }>>(
    `/api/applications/${id}/reject`,
    { method: "POST", body: { comment } },
  );
  return res.data;
}

export async function decideApplication(id: string, comment?: string): Promise<void> {
  await apiRequest<void>(`/api/applications/${id}/decide`, {
    method: "POST",
    body: { comment: comment ?? "" },
  });
}

export async function closeApplication(id: string): Promise<{ id: string; status: string; closedAt: string }> {
  const res = await apiRequest<DataResponse<{ id: string; status: string; closedAt: string }>>(
    `/api/applications/${id}/close`,
    { method: "POST" },
  );
  return res.data;
}
