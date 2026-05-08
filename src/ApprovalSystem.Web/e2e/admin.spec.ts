import { test, expect } from "@playwright/test";
import {
  mockAdminUser,
  mockRoutesResponse,
  mockUsersResponse,
  seedAuth,
  seedAuthAs,
} from "./helpers";

// ── 管理画面アクセス制御 ───────────────────────────────────────────────

test.describe("管理画面アクセス制御", () => {
  test("TimeManager権限なしのユーザーは管理者権限メッセージが表示される", async ({ page }) => {
    // mockUser は roles: ["Applicant"] のみ（TimeManager なし）
    await seedAuth(page);
    await page.goto("/admin/users");
    await expect(page.getByText("管理者権限が必要です。")).toBeVisible();
  });
});

// ── ユーザー管理 ───────────────────────────────────────────────────────

test.describe("ユーザー管理", () => {
  test.beforeEach(async ({ page }) => {
    // LIFO: 先に汎用ルート、後から詳細ルートを登録
    await page.route("**/api/users*", (route) =>
      route.fulfill({ json: mockUsersResponse }),
    );
    await seedAuthAs(page, mockAdminUser);
  });

  test("ユーザー一覧が表示される", async ({ page }) => {
    await page.goto("/admin/users");

    await expect(page.getByRole("cell", { name: "山田太郎" })).toBeVisible();
    await expect(page.getByRole("cell", { name: "田中一郎" })).toBeVisible();
    // "有効"/"無効" は状態セル内の span で表示（select option と混在するため cell で絞る）
    await expect(page.getByRole("cell", { name: "有効", exact: true })).toBeVisible();
    await expect(page.getByRole("cell", { name: "無効", exact: true })).toBeVisible();
  });

  test("新規ユーザーリンクが /admin/users/new へ遷移する", async ({ page }) => {
    await page.goto("/admin/users");

    const link = page.getByRole("link", { name: "+ 新規ユーザー" });
    await expect(link).toBeVisible();
    await expect(link).toHaveAttribute("href", "/admin/users/new");
  });

  test("有効ユーザーの無効化ダイアログが表示される", async ({ page }) => {
    await page.goto("/admin/users");

    // 有効ユーザー行の「無効化」ボタンをクリック
    await page.getByRole("button", { name: "無効化" }).click();

    // ConfirmDialog が開いて対象ユーザー名が表示される
    await expect(page.getByRole("heading", { name: "ユーザーを無効化" })).toBeVisible();
    await expect(page.getByText("山田太郎 を無効化します。よろしいですか？")).toBeVisible();

    // キャンセルでダイアログを閉じる
    await page.getByRole("button", { name: "キャンセル" }).click();
    await expect(page.getByRole("heading", { name: "ユーザーを無効化" })).not.toBeVisible();
  });
});

// ── 決裁ルート管理 ────────────────────────────────────────────────────

test.describe("決裁ルート管理", () => {
  test.beforeEach(async ({ page }) => {
    await page.route("**/api/approval-routes*", (route) =>
      route.fulfill({ json: mockRoutesResponse }),
    );
    await seedAuthAs(page, mockAdminUser);
  });

  test("ルート一覧が表示される", async ({ page }) => {
    await page.goto("/admin/routes");

    await expect(page.getByRole("cell", { name: "標準ルート" })).toBeVisible();
    await expect(page.getByRole("cell", { name: "田中一郎" })).toBeVisible();
    await expect(page.getByRole("cell", { name: "2" })).toBeVisible();
  });

  test("新規ルートリンクが /admin/routes/new へ遷移する", async ({ page }) => {
    await page.goto("/admin/routes");

    const link = page.getByRole("link", { name: "+ 新規ルート" });
    await expect(link).toBeVisible();
    await expect(link).toHaveAttribute("href", "/admin/routes/new");
  });

  test("ルート削除ダイアログが表示されキャンセルで閉じる", async ({ page }) => {
    await page.goto("/admin/routes");

    await page.getByRole("button", { name: "削除" }).click();

    await expect(page.getByRole("heading", { name: "ルート削除" })).toBeVisible();
    await expect(page.getByText("「標準ルート」を削除します。よろしいですか？")).toBeVisible();

    await page.getByRole("button", { name: "キャンセル" }).click();
    await expect(page.getByRole("heading", { name: "ルート削除" })).not.toBeVisible();
  });
});
