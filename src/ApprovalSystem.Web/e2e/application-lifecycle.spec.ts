import { test, expect } from "@playwright/test";
import {
  mockAdminUser,
  mockCloseResponse,
  mockCreateResponse,
  mockDetailDecided,
  mockDetailDraft,
  mockDetailInProgressStep1,
  mockDetailInProgressStep2,
  mockNewDraftDetail,
  mockRejectResponse,
  mockSubmitResponse,
  seedAuth,
  seedAuthAs,
} from "./helpers";

// ── 新規申請フォーム ───────────────────────────────────────────────────

test.describe("新規申請フォーム", () => {
  test.beforeEach(async ({ page }) => {
    await page.route("**/api/leave-balance/**", (route) =>
      route.fulfill({ status: 404, json: {} }),
    );
    await seedAuth(page);
  });

  test("下書き保存で詳細ページへ遷移する", async ({ page }) => {
    // LIFO: 詳細ルートを後から登録して /app-1 を捕捉
    await page.route("**/api/applications/app-1", (route) =>
      route.fulfill({ json: mockDetailDraft }),
    );
    await page.route("**/api/applications/leave", (route) =>
      route.fulfill({ json: mockCreateResponse }),
    );

    await page.goto("/applications/new");
    // デフォルト値（Hour取得, 09:00-10:00）で即送信可能
    await page.getByRole("button", { name: "下書き保存" }).click();

    await expect(page.getByText("下書きを保存しました")).toBeVisible();
    await expect(page).toHaveURL("/applications/app-1");
  });

  test("提出でアプリ番号が採番されトーストが表示される", async ({ page }) => {
    await page.route("**/api/applications/app-1", (route) =>
      route.fulfill({ json: mockDetailInProgressStep1 }),
    );
    await page.route("**/api/applications/app-1/submit", (route) =>
      route.fulfill({ json: mockSubmitResponse }),
    );
    await page.route("**/api/applications/leave", (route) =>
      route.fulfill({ json: mockCreateResponse }),
    );

    await page.goto("/applications/new");
    await page.getByRole("button", { name: "提出" }).click();

    await expect(page.getByText("申請を提出しました（2026-05-0001）")).toBeVisible();
    await expect(page).toHaveURL("/applications/app-1");
  });
});

// ── 申請詳細 - 承認者操作 ──────────────────────────────────────────────

test.describe("申請詳細 - 承認者操作", () => {
  // user-1 が step1 Approval 担当 → 承認/差し戻しボタンが出る
  test.beforeEach(async ({ page }) => {
    await page.route("**/api/leave-balance/**", (route) =>
      route.fulfill({ status: 404, json: {} }),
    );
    await seedAuth(page);
  });

  test("承認ダイアログで承認できる", async ({ page }) => {
    // LIFO: action ルートを先に登録 → GET ルートを後から登録して優先させる
    await page.route("**/api/applications/app-1/approve", (route) =>
      route.fulfill({ status: 204, body: "" }),
    );
    await page.route("**/api/applications/app-1", (route) =>
      route.fulfill({ json: mockDetailInProgressStep1 }),
    );

    await page.goto("/applications/app-1");
    await expect(page.getByRole("button", { name: "承認", exact: true })).toBeVisible();

    await page.getByRole("button", { name: "承認", exact: true }).click();
    // CommentDialog が開く（h1 "承認決裁システム" と区別するため exact: true）
    await expect(page.getByRole("heading", { name: "承認", exact: true })).toBeVisible();
    await page.getByRole("button", { name: "承認する" }).click();

    await expect(page.getByText("承認しました")).toBeVisible();
  });

  test("差し戻しにはコメントが必須でダイアログエラーが表示される", async ({ page }) => {
    await page.route("**/api/applications/app-1", (route) =>
      route.fulfill({ json: mockDetailInProgressStep1 }),
    );

    await page.goto("/applications/app-1");
    await expect(page.getByRole("button", { name: "差し戻し" })).toBeVisible();

    await page.getByRole("button", { name: "差し戻し" }).click();
    await expect(page.getByRole("heading", { name: "差し戻し" })).toBeVisible();
    // コメント未入力で送信するとエラーメッセージが出る
    await page.getByRole("button", { name: "差し戻す" }).click();
    await expect(page.getByText("コメントは必須です")).toBeVisible();
  });

  test("差し戻しで新ドラフトに遷移する", async ({ page }) => {
    // LIFO: 詳細ルートを後から登録
    await page.route("**/api/applications/app-draft", (route) =>
      route.fulfill({ json: mockNewDraftDetail }),
    );
    await page.route("**/api/applications/app-1/reject", (route) =>
      route.fulfill({ json: mockRejectResponse }),
    );
    await page.route("**/api/applications/app-1", (route) =>
      route.fulfill({ json: mockDetailInProgressStep1 }),
    );

    await page.goto("/applications/app-1");
    await expect(page.getByRole("button", { name: "差し戻し" })).toBeVisible();

    await page.getByRole("button", { name: "差し戻し" }).click();
    await expect(page.getByRole("heading", { name: "差し戻し" })).toBeVisible();
    await page.locator("textarea").fill("添付資料が不足しています");
    await page.getByRole("button", { name: "差し戻す" }).click();

    await expect(page.getByText("差し戻しました（新申請を作成）")).toBeVisible();
    await expect(page).toHaveURL("/applications/app-draft");
  });
});

// ── 申請詳細 - 決裁者操作 ──────────────────────────────────────────────

test.describe("申請詳細 - 決裁者操作", () => {
  // user-1 が step2 Decision 担当 → 決裁ボタンが出る
  test.beforeEach(async ({ page }) => {
    await page.route("**/api/leave-balance/**", (route) =>
      route.fulfill({ status: 404, json: {} }),
    );
    await seedAuth(page);
  });

  test("決裁でDecidedになりトーストが表示される", async ({ page }) => {
    // LIFO: action ルートを先に登録 → GET ルートを後から登録して優先させる
    await page.route("**/api/applications/app-1/decide", (route) =>
      route.fulfill({ status: 204, body: "" }),
    );
    await page.route("**/api/applications/app-1", (route) =>
      route.fulfill({ json: mockDetailInProgressStep2 }),
    );

    await page.goto("/applications/app-1");
    await expect(page.getByRole("button", { name: "決裁", exact: true })).toBeVisible();

    await page.getByRole("button", { name: "決裁", exact: true }).click();
    // CommentDialog が開く（h1, "決裁ルート" h3 と区別するため exact: true）
    await expect(page.getByRole("heading", { name: "決裁", exact: true })).toBeVisible();
    await page.getByRole("button", { name: "決裁する" }).click();

    await expect(page.getByText("決裁しました")).toBeVisible();
  });
});

// ── 申請詳細 - クローズ操作 ────────────────────────────────────────────

test.describe("申請詳細 - クローズ操作", () => {
  // TimeManager ロールを持つユーザーでログイン
  test.beforeEach(async ({ page }) => {
    await page.route("**/api/leave-balance/**", (route) =>
      route.fulfill({ status: 404, json: {} }),
    );
    await seedAuthAs(page, mockAdminUser);
  });

  test("Decided状態でTimeManagerはクローズできる", async ({ page }) => {
    // LIFO: action ルートを先に登録 → GET ルートを後から登録して優先させる
    await page.route("**/api/applications/app-1/close", (route) =>
      route.fulfill({ json: mockCloseResponse }),
    );
    await page.route("**/api/applications/app-1", (route) =>
      route.fulfill({ json: mockDetailDecided }),
    );

    await page.goto("/applications/app-1");
    await expect(page.getByRole("button", { name: "クローズ", exact: true })).toBeVisible();

    // ActionBar の「クローズ」ボタンをクリック → ConfirmDialog が開く
    await page.getByRole("button", { name: "クローズ", exact: true }).click();
    await expect(page.getByText("この申請をクローズします。よろしいですか？")).toBeVisible();
    // ConfirmDialog 内の確認ボタン（ダイアログの「クローズ」）をクリック
    await page.locator(".fixed").getByRole("button", { name: "クローズ" }).click();

    await expect(page.getByText("クローズしました")).toBeVisible();
  });
});
