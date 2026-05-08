import { apiRequest } from "./client";
import { DataResponse, LoginResponse } from "./types";

export async function loginRequest(
  email: string,
  password: string,
  tenantCode?: string,
): Promise<LoginResponse> {
  const res = await apiRequest<DataResponse<LoginResponse>>("/api/auth/login", {
    method: "POST",
    body: { tenantCode: tenantCode || null, email, password },
    _skipRefresh: true,
  });
  return res.data;
}

export interface RefreshResponse {
  accessToken: string;
  expiresInSeconds: number;
  refreshToken: string;
}

export async function logoutRequest(refreshToken: string): Promise<void> {
  await apiRequest<void>("/api/auth/logout", {
    method: "POST",
    body: { refreshToken },
    _skipRefresh: true,
  });
}
