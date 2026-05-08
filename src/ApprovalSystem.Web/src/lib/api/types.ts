export type ApplicationStatus =
  | "Draft"
  | "InProgress"
  | "Decided"
  | "Closed"
  | "Rejected"
  | "Cancelled";

export type StepType = "Consulted" | "Approval" | "Decision";

export interface LoginUser {
  id: string;
  displayName: string;
  email: string;
  tenantId: string | null;
  roles: string[];
  isSystemAdmin: boolean;
}

export interface LoginResponse {
  accessToken: string;
  expiresInSeconds: number;
  refreshToken: string;
  user: LoginUser;
}

export interface LeaveSummary {
  leaveType: "AnnualPaidLeave";
  takeUnit: "Hour" | "Day";
  dateFrom: string;
  dateTo: string;
  timeFrom: string | null;
  timeTo: string | null;
  totalMinutes: number;
  totalDays: number;
}

export interface ApplicationListItem {
  id: string;
  applicationNumber: string;
  applicantUserId: string;
  applicantDisplayName: string;
  status: ApplicationStatus;
  currentStepOrder: number;
  leave: LeaveSummary | null;
  submittedAt: string | null;
}

export interface AssigneeSummary {
  id: string;
  displayName: string;
  email: string;
}

export interface RouteStepView {
  stepOrder: number;
  stepType: StepType;
  assignee: AssigneeSummary;
  status: string;
  actionAt: string | null;
  comment: string | null;
}

export interface StepLogView {
  stepOrder: number;
  stepType: StepType;
  action: string;
  assigneeUserId: string;
  assigneeDisplayName: string;
  isProxy: boolean;
  actionAt: string;
  comment: string | null;
}

export interface ApplicationDetail {
  id: string;
  applicationNumber: string;
  status: ApplicationStatus;
  currentStepOrder: number;
  applicant: {
    id: string;
    displayName: string;
    email: string;
    department: string | null;
  };
  leave: LeaveSummary | null;
  route: RouteStepView[];
  logs: StepLogView[];
  parentApplicationId: string | null;
  submittedAt: string | null;
  decidedAt: string | null;
  closedAt: string | null;
}

export interface PagedResponse<T> {
  data: T[];
  pagination: { page: number; pageSize: number; totalCount: number };
}

export interface DataResponse<T> {
  data: T;
}

export interface ApiErrorBody {
  error?: { code?: string; message?: string };
}

export class ApiError extends Error {
  constructor(public status: number, public code: string | undefined, message: string) {
    super(message);
  }
}
