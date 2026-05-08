import { Page } from "@playwright/test";

const AUTH_KEY = "approval-system.auth";

export const mockUser = {
  id: "user-1",
  displayName: "山田太郎",
  email: "yamada@demo.local",
  tenantId: "tenant-1",
  roles: ["Applicant"],
  isSystemAdmin: false,
};

export const mockAdminUser = {
  id: "user-1",
  displayName: "山田太郎",
  email: "yamada@demo.local",
  tenantId: "tenant-1",
  roles: ["Applicant", "TimeManager"],
  isSystemAdmin: false,
};

export const mockLoginResponse = {
  data: {
    accessToken: "mock-access-token",
    expiresInSeconds: 3600,
    refreshToken: "mock-refresh-token",
    user: mockUser,
  },
};

export const mockRefreshResponse = {
  data: {
    accessToken: "mock-access-token-2",
    expiresInSeconds: 3600,
    refreshToken: "mock-refresh-token-2",
  },
};

/** localStorage にログイン済み状態をセットする（ページ navigate 前に呼ぶ） */
export async function seedAuth(page: Page) {
  await seedAuthAs(page, mockUser);
}

/** 任意のユーザーで localStorage にログイン済み状態をセットする */
export async function seedAuthAs(page: Page, user: typeof mockUser) {
  await page.goto("/login");
  await page.evaluate(
    ({ key, value }) => localStorage.setItem(key, JSON.stringify(value)),
    {
      key: AUTH_KEY,
      value: {
        accessToken: "mock-access-token",
        expiresAt: Date.now() + 3600 * 1000,
        refreshToken: "mock-refresh-token",
        user,
      },
    },
  );
}

/** /api/applications 一覧のモックレスポンス */
export const mockApplicationsResponse = {
  data: [
    {
      id: "app-1",
      applicationNumber: "2026-05-0001",
      applicantUserId: "user-1",
      applicantDisplayName: "山田太郎",
      status: "InProgress",
      currentStepOrder: 1,
      leave: {
        leaveType: "AnnualPaidLeave",
        takeUnit: "Day",
        dateFrom: "2026-06-01",
        dateTo: "2026-06-01",
        timeFrom: null,
        timeTo: null,
        totalMinutes: 480,
        totalDays: 1,
      },
      submittedAt: "2026-05-08T10:00:00Z",
    },
  ],
  pagination: { page: 1, pageSize: 20, totalCount: 1 },
};

// ── 申請ライフサイクル用モックデータ ─────────────────────────────────────

const mockLeaveDetail = {
  leaveType: "AnnualPaidLeave",
  takeUnit: "Hour",
  dateFrom: "2026-05-10",
  dateTo: "2026-05-10",
  timeFrom: "09:00",
  timeTo: "11:00",
  totalMinutes: 120,
  totalDays: 0.26,
};

/** POST /api/applications/leave のモックレスポンス */
export const mockCreateResponse = { data: { id: "app-1" } };

/** POST /api/applications/:id/submit のモックレスポンス */
export const mockSubmitResponse = {
  data: { applicationNumber: "2026-05-0001", status: "InProgress" },
};

/** POST /api/applications/:id/reject のモックレスポンス */
export const mockRejectResponse = {
  data: { newApplicationId: "app-draft", newApplicationNumber: null },
};

/** POST /api/applications/:id/close のモックレスポンス */
export const mockCloseResponse = {
  data: { id: "app-1", status: "Closed", closedAt: "2026-05-08T13:00:00Z" },
};

/** GET /api/applications/app-1 — Draft 状態（申請者 = user-1） */
export const mockDetailDraft = {
  data: {
    id: "app-1",
    applicationNumber: null,
    status: "Draft",
    currentStepOrder: 1,
    applicant: { id: "user-1", displayName: "山田太郎", email: "yamada@demo.local", department: null },
    leave: mockLeaveDetail,
    route: [],
    logs: [],
    parentApplicationId: null,
    submittedAt: null,
    decidedAt: null,
    closedAt: null,
  },
};

/** GET /api/applications/app-1 — InProgress step1 Approval（user-1 が担当） */
export const mockDetailInProgressStep1 = {
  data: {
    id: "app-1",
    applicationNumber: "2026-05-0001",
    status: "InProgress",
    currentStepOrder: 1,
    applicant: { id: "user-2", displayName: "田中一郎", email: "tanaka@demo.local", department: "営業部" },
    leave: mockLeaveDetail,
    route: [
      {
        stepOrder: 1, stepType: "Approval",
        assignee: { id: "user-1", displayName: "山田太郎", email: "yamada@demo.local" },
        status: "Pending", actionAt: null, comment: null,
      },
      {
        stepOrder: 2, stepType: "Decision",
        assignee: { id: "user-3", displayName: "鈴木次郎", email: "suzuki@demo.local" },
        status: "Pending", actionAt: null, comment: null,
      },
    ],
    logs: [],
    parentApplicationId: null,
    submittedAt: "2026-05-08T10:00:00Z",
    decidedAt: null,
    closedAt: null,
  },
};

/** GET /api/applications/app-1 — InProgress step2 Decision（user-1 が担当） */
export const mockDetailInProgressStep2 = {
  data: {
    id: "app-1",
    applicationNumber: "2026-05-0001",
    status: "InProgress",
    currentStepOrder: 2,
    applicant: { id: "user-2", displayName: "田中一郎", email: "tanaka@demo.local", department: "営業部" },
    leave: mockLeaveDetail,
    route: [
      {
        stepOrder: 1, stepType: "Approval",
        assignee: { id: "user-3", displayName: "鈴木次郎", email: "suzuki@demo.local" },
        status: "approved", actionAt: "2026-05-08T11:00:00Z", comment: null,
      },
      {
        stepOrder: 2, stepType: "Decision",
        assignee: { id: "user-1", displayName: "山田太郎", email: "yamada@demo.local" },
        status: "Pending", actionAt: null, comment: null,
      },
    ],
    logs: [],
    parentApplicationId: null,
    submittedAt: "2026-05-08T10:00:00Z",
    decidedAt: null,
    closedAt: null,
  },
};

/** GET /api/applications/app-1 — Decided */
export const mockDetailDecided = {
  data: {
    id: "app-1",
    applicationNumber: "2026-05-0001",
    status: "Decided",
    currentStepOrder: 2,
    applicant: { id: "user-2", displayName: "田中一郎", email: "tanaka@demo.local", department: "営業部" },
    leave: mockLeaveDetail,
    route: [
      {
        stepOrder: 1, stepType: "Approval",
        assignee: { id: "user-3", displayName: "鈴木次郎", email: "suzuki@demo.local" },
        status: "approved", actionAt: "2026-05-08T11:00:00Z", comment: null,
      },
      {
        stepOrder: 2, stepType: "Decision",
        assignee: { id: "user-1", displayName: "山田太郎", email: "yamada@demo.local" },
        status: "decided", actionAt: "2026-05-08T12:00:00Z", comment: null,
      },
    ],
    logs: [],
    parentApplicationId: null,
    submittedAt: "2026-05-08T10:00:00Z",
    decidedAt: "2026-05-08T12:00:00Z",
    closedAt: null,
  },
};

/** GET /api/applications/app-draft — 差し戻し後の新ドラフト */
export const mockNewDraftDetail = {
  data: {
    id: "app-draft",
    applicationNumber: null,
    status: "Draft",
    currentStepOrder: 1,
    applicant: { id: "user-2", displayName: "田中一郎", email: "tanaka@demo.local", department: "営業部" },
    leave: mockLeaveDetail,
    route: [],
    logs: [],
    parentApplicationId: "app-1",
    submittedAt: null,
    decidedAt: null,
    closedAt: null,
  },
};

// ── 管理画面用モックデータ ──────────────────────────────────────────────

/** GET /api/users のモックレスポンス */
export const mockUsersResponse = {
  data: [
    {
      id: "user-1",
      displayName: "山田太郎",
      email: "yamada@demo.local",
      department: "営業部",
      roles: ["Applicant", "TimeManager"],
      isActive: true,
    },
    {
      id: "user-2",
      displayName: "田中一郎",
      email: "tanaka@demo.local",
      department: null,
      roles: ["Applicant"],
      isActive: false,
    },
  ],
  pagination: { page: 1, pageSize: 20, totalCount: 2 },
};

/** GET /api/approval-routes のモックレスポンス */
export const mockRoutesResponse = {
  data: [
    {
      id: "route-1",
      name: "標準ルート",
      applicantUserId: "user-2",
      applicantDisplayName: "田中一郎",
      stepCount: 2,
    },
  ],
};

/** /api/applications/:id 詳細のモックレスポンス */
export const mockApplicationDetailResponse = {
  data: {
    id: "app-1",
    applicationNumber: "2026-05-0001",
    status: "InProgress",
    currentStepOrder: 1,
    applicant: {
      id: "user-1",
      displayName: "山田太郎",
      email: "yamada@demo.local",
      department: "営業部",
    },
    leave: {
      leaveType: "AnnualPaidLeave",
      takeUnit: "Day",
      dateFrom: "2026-06-01",
      dateTo: "2026-06-01",
      timeFrom: null,
      timeTo: null,
      totalMinutes: 480,
      totalDays: 1,
    },
    route: [
      {
        stepOrder: 1,
        stepType: "Approval",
        assignee: { id: "user-2", displayName: "鈴木次郎", email: "suzuki@demo.local" },
        status: "Pending",
        actionAt: null,
        comment: null,
      },
    ],
    logs: [],
    parentApplicationId: null,
    submittedAt: "2026-05-08T10:00:00Z",
    decidedAt: null,
    closedAt: null,
  },
};
