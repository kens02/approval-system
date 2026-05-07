import { apiRequest } from "./client";
import { DataResponse } from "./types";

export interface SystemSettings {
  monthlyGrantDays: number;
  maxCarryoverDays: number;
  workMinutesPerDay: number;
  fiscalYearStartMonth: number;
}

export async function getSystemSettings(): Promise<SystemSettings> {
  const res = await apiRequest<DataResponse<SystemSettings>>("/api/system-settings");
  return res.data;
}

export async function updateSystemSettings(payload: SystemSettings): Promise<void> {
  await apiRequest<void>("/api/system-settings", { method: "PUT", body: payload });
}
