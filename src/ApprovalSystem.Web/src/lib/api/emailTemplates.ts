import { apiRequest } from "./client";
import { DataResponse } from "./types";

export type EventType =
  | "Submitted"
  | "StepApproved"
  | "Rejected"
  | "Decided"
  | "Closed"
  | "Cancelled";

export interface EmailTemplateListItem {
  id: string;
  routeId: string | null;
  routeName: string | null;
  eventType: EventType;
  subjectTemplate: string;
  isHtml: boolean;
}

export interface EmailTemplateDetail {
  id: string;
  routeId: string | null;
  routeName: string | null;
  eventType: EventType;
  subjectTemplate: string;
  bodyTemplate: string;
  isHtml: boolean;
}

export interface EmailTemplatePayload {
  routeId: string | null;
  eventType: EventType;
  subjectTemplate: string;
  bodyTemplate: string;
  isHtml: boolean;
}

export async function listTemplates(params: { routeId?: string; eventType?: EventType } = {}): Promise<EmailTemplateListItem[]> {
  const res = await apiRequest<DataResponse<EmailTemplateListItem[]>>("/api/email-templates", {
    query: { routeId: params.routeId, eventType: params.eventType },
  });
  return res.data;
}

export async function getTemplate(id: string): Promise<EmailTemplateDetail> {
  const res = await apiRequest<DataResponse<EmailTemplateDetail>>(`/api/email-templates/${id}`);
  return res.data;
}

export async function createTemplate(payload: EmailTemplatePayload): Promise<{ id: string }> {
  const res = await apiRequest<DataResponse<{ id: string }>>("/api/email-templates", {
    method: "POST",
    body: payload,
  });
  return res.data;
}

export async function updateTemplate(id: string, payload: EmailTemplatePayload): Promise<void> {
  await apiRequest<void>(`/api/email-templates/${id}`, { method: "PUT", body: payload });
}

export async function deleteTemplate(id: string): Promise<void> {
  await apiRequest<void>(`/api/email-templates/${id}`, { method: "DELETE" });
}
