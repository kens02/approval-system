import { apiRequest } from "./client";
import { DataResponse } from "./types";

export type StepType = "Consulted" | "Approval" | "Decision";

export interface RouteListItem {
  id: string;
  name: string;
  applicantUserId: string;
  applicantDisplayName: string;
  stepCount: number;
}

export interface RouteStepView {
  stepOrder: number;
  stepType: StepType;
  assigneeUserId: string;
  assigneeDisplayName: string | null;
}

export interface RouteDetail {
  id: string;
  name: string;
  applicantUserId: string;
  applicantDisplayName: string;
  steps: RouteStepView[];
}

export interface RouteStepInput {
  stepOrder: number;
  stepType: StepType;
  assigneeUserId: string;
}

export interface RoutePayload {
  name: string;
  applicantUserId: string;
  steps: RouteStepInput[];
}

export async function listRoutes(applicantUserId?: string): Promise<RouteListItem[]> {
  const res = await apiRequest<DataResponse<RouteListItem[]>>("/api/approval-routes", {
    query: { applicantId: applicantUserId },
  });
  return res.data;
}

export async function getRoute(id: string): Promise<RouteDetail> {
  const res = await apiRequest<DataResponse<RouteDetail>>(`/api/approval-routes/${id}`);
  return res.data;
}

export async function createRoute(payload: RoutePayload): Promise<{ id: string }> {
  const res = await apiRequest<DataResponse<{ id: string }>>("/api/approval-routes", {
    method: "POST",
    body: payload,
  });
  return res.data;
}

export async function updateRoute(id: string, payload: RoutePayload): Promise<void> {
  await apiRequest<void>(`/api/approval-routes/${id}`, { method: "PUT", body: payload });
}

export async function deleteRoute(id: string): Promise<void> {
  await apiRequest<void>(`/api/approval-routes/${id}`, { method: "DELETE" });
}
