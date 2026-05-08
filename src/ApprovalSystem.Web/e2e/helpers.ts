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
  await page.goto("/login");
  await page.evaluate(
    ({ key, value }) => localStorage.setItem(key, JSON.stringify(value)),
    {
      key: AUTH_KEY,
      value: {
        accessToken: "mock-access-token",
        expiresAt: Date.now() + 3600 * 1000,
        refreshToken: "mock-refresh-token",
        user: mockUser,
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
