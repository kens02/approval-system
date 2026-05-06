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
  });
  return res.data;
}
