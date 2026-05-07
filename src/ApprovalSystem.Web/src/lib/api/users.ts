import { apiRequest } from "./client";
import { DataResponse, PagedResponse } from "./types";

export interface UserListItem {
  id: string;
  displayName: string;
  email: string;
  department: string | null;
  roles: string[];
  isActive: boolean;
}

export interface UserDetail {
  id: string;
  nameLast: string;
  nameFirst: string;
  displayName: string;
  email: string;
  department: string | null;
  roles: string[];
  isActive: boolean;
}

export interface CreateUserPayload {
  nameLast: string;
  nameFirst: string;
  displayName: string;
  email: string;
  department?: string | null;
  roles: string[];
  password: string;
}

export interface UpdateUserPayload {
  nameLast: string;
  nameFirst: string;
  displayName: string;
  email: string;
  department?: string | null;
  roles: string[];
  isActive: boolean;
  password?: string;
}

export interface ListUsersParams {
  q?: string;
  isActive?: boolean;
  page?: number;
  pageSize?: number;
}

export async function listUsers(params: ListUsersParams = {}): Promise<PagedResponse<UserListItem>> {
  return apiRequest<PagedResponse<UserListItem>>("/api/users", {
    query: {
      q: params.q,
      isActive: params.isActive === undefined ? undefined : String(params.isActive),
      page: params.page,
      pageSize: params.pageSize,
    },
  });
}

export async function getUser(id: string): Promise<UserDetail> {
  const res = await apiRequest<DataResponse<UserDetail>>(`/api/users/${id}`);
  return res.data;
}

export async function createUser(payload: CreateUserPayload): Promise<{ id: string }> {
  const res = await apiRequest<DataResponse<{ id: string }>>("/api/users", {
    method: "POST",
    body: payload,
  });
  return res.data;
}

export async function updateUser(id: string, payload: UpdateUserPayload): Promise<void> {
  await apiRequest<void>(`/api/users/${id}`, { method: "PUT", body: payload });
}

export async function deactivateUser(id: string): Promise<void> {
  await apiRequest<void>(`/api/users/${id}`, { method: "DELETE" });
}
