import { apiRequest } from "./client";
import { DataResponse } from "./types";

export interface LeaveBalanceSummary {
  userId: string;
  asOf: string;
  fiscalYear: number;
  carriedOverDays: number;
  grantedDaysYTD: number;
  usedDaysYTD: number;
  remainingDays: number;
  remainingMinutes: number;
}

export interface UpdateLeaveBalancePayload {
  balanceYear: number;
  balanceMonth: number;
  carryOverDays: number;
  grantedDays: number;
}

export async function getLeaveBalance(userId: string, asOf?: string): Promise<LeaveBalanceSummary> {
  const res = await apiRequest<DataResponse<LeaveBalanceSummary>>(`/api/leave-balance/${userId}`, {
    query: { asOf },
  });
  return res.data;
}

export async function updateLeaveBalance(
  userId: string,
  payload: UpdateLeaveBalancePayload,
): Promise<void> {
  await apiRequest<void>(`/api/leave-balance/${userId}`, {
    method: "PUT",
    body: payload,
  });
}
