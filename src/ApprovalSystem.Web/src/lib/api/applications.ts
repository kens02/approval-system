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
