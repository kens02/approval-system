import { test, expect } from "@playwright/test";
import {
  mockApplicationDetailResponse,
  mockApplicationsResponse,
  seedAuth,
} from "./helpers";

test.describe("申請一覧", () => {
  test.beforeEach(async ({ page }) => {
    // LIFO: 先に汎用ルート登録 → 後から詳細ルートを登録するとそちらが優先される
    await page.route("**/api/applications*", (route) =>
      route.fulfill({ json: mockApplicationsResponse }),
    );
    await page.route("**/api/leave-balance/**", (route) =>
      route.fulfill({ status: 404, json: {} }),
    );
    await seedAuth(page);
  });

  test("申請一覧ページを開くと申請が表示される", async ({ page }) => {
    await page.goto("/applications");
    await expect(page.getByText("2026-05-0001")).toBeVisible();
    await expect(page.getByRole("cell", { name: "山田太郎" })).toBeVisible();
  });

  test("一覧の申請番号リンクをクリックすると詳細へ遷移する", async ({ page }) => {
    // 詳細ルートを後から登録して LIFO 優先で /api/applications/app-1 を捕捉する
    await page.route("**/api/applications/app-1", (route) =>
      route.fulfill({ json: mockApplicationDetailResponse }),
    );

    await page.goto("/applications");
    await page.getByText("2026-05-0001").click();
    await expect(page).toHaveURL("/applications/app-1");

    // 詳細ページは applicationNumber を h2 で表示する
    await expect(page.locator("h2").filter({ hasText: "2026-05-0001" })).toBeVisible();
  });

  test("ステータスフィルタで一覧を絞り込める", async ({ page }) => {
    await page.goto("/applications");
    const select = page.getByRole("combobox").first();
    await select.selectOption("InProgress");
    await expect(page.getByText("2026-05-0001")).toBeVisible();
  });

  test("新規申請ボタンが表示される", async ({ page }) => {
    await page.goto("/applications");
    await expect(page.getByRole("link", { name: "+ 新規申請" })).toBeVisible();
  });
});

test.describe("ダッシュボード", () => {
  test.beforeEach(async ({ page }) => {
    await page.route("**/api/applications*", (route) =>
      route.fulfill({ json: { data: [], pagination: { page: 1, pageSize: 1, totalCount: 3 } } }),
    );
    await page.route("**/api/leave-balance/**", (route) =>
      route.fulfill({ status: 404, json: {} }),
    );
    await seedAuth(page);
  });

  test("ダッシュボードにユーザー名が表示される", async ({ page }) => {
    await page.goto("/");
    await expect(page.getByText("山田太郎 さん、こんにちは")).toBeVisible();
  });

  test("申請一覧を開くリンクが表示される", async ({ page }) => {
    await page.goto("/");
    await expect(page.getByRole("link", { name: "申請一覧を開く" })).toBeVisible();
  });

  test("新規申請リンクが表示される", async ({ page }) => {
    await page.goto("/");
    await expect(page.getByRole("link", { name: "+ 新規申請" })).toBeVisible();
  });
});
