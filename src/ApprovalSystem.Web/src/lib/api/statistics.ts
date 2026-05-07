import { apiRequest } from "./client";
import { DataResponse } from "./types";

export type StatisticsPeriodKind = "fiscal" | "calendar";
export type LeaveType = "AnnualPaidLeave";

export interface LeaveStatistics {
  period: { from: string; to: string };
  byMonth: { month: string; totalDays: number }[];
  byUser: {
    userId: string;
    displayName: string;
    usedDays: number;
    remainingDays: number;
  }[];
  byLeaveType: { leaveType: LeaveType; totalDays: number }[];
  pendingApprovalCount: number;
  pendingCloseCount: number;
}

export interface LeaveStatisticsParams {
  period?: StatisticsPeriodKind;
  year?: number;
  userId?: string;
  department?: string;
}

export async function getLeaveStatistics(
  params: LeaveStatisticsParams = {},
): Promise<LeaveStatistics> {
  const res = await apiRequest<DataResponse<LeaveStatistics>>("/api/statistics/leave", {
    query: {
      period: params.period,
      year: params.year,
      userId: params.userId,
      department: params.department,
    },
  });
  return res.data;
}
