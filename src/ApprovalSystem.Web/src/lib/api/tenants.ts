import { apiRequest } from "./client";
import { DataResponse, PagedResponse } from "./types";

export interface TenantListItem {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
  createdAt: string;
}

export interface TenantDetail extends TenantListItem {
  updatedAt: string;
}

export interface TenantStats {
  tenantId: string;
  userCount: number;
  applicationCount: {
    total: number;
    draft: number;
    inProgress: number;
    decided: number;
    closed: number;
    rejected: number;
    cancelled: number;
  };
  lastActivityAt: string | null;
}

export interface CreateTenantPayload {
  code: string;
  name: string;
  initialAdmin: {
    email: string;
    displayName: string;
    password: string;
  };
}

export interface UpdateTenantPayload {
  name: string;
  isActive: boolean;
}

export interface ListTenantsParams {
  isActive?: boolean;
  page?: number;
  pageSize?: number;
}

export async function listTenants(params: ListTenantsParams = {}): Promise<PagedResponse<TenantListItem>> {
  return apiRequest<PagedResponse<TenantListItem>>("/api/admin/tenants", {
    query: {
      isActive: params.isActive === undefined ? undefined : String(params.isActive),
      page: params.page,
      pageSize: params.pageSize,
    },
  });
}

export async function getTenant(id: string): Promise<TenantDetail> {
  const res = await apiRequest<DataResponse<TenantDetail>>(`/api/admin/tenants/${id}`);
  return res.data;
}

export async function createTenant(payload: CreateTenantPayload): Promise<{ id: string }> {
  const res = await apiRequest<DataResponse<{ id: string }>>("/api/admin/tenants", {
    method: "POST",
    body: payload,
  });
  return res.data;
}

export async function updateTenant(id: string, payload: UpdateTenantPayload): Promise<void> {
  await apiRequest<void>(`/api/admin/tenants/${id}`, { method: "PUT", body: payload });
}

export async function deactivateTenant(id: string): Promise<void> {
  await apiRequest<void>(`/api/admin/tenants/${id}`, { method: "DELETE" });
}

export async function getTenantStats(id: string): Promise<TenantStats> {
  const res = await apiRequest<DataResponse<TenantStats>>(`/api/admin/tenants/${id}/stats`);
  return res.data;
}
