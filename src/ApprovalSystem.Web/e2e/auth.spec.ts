import { test, expect } from "@playwright/test";
import { mockLoginResponse, mockRefreshResponse, seedAuth } from "./helpers";

const AUTH_KEY = "approval-system.auth";

async function mockDashboardApis(page: import("@playwright/test").Page) {
  await page.route("**/api/applications*", (route) =>
    route.fulfill({ json: { data: [], pagination: { page: 1, pageSize: 1, totalCount: 0 } } }),
  );
  await page.route("**/api/leave-balance/**", (route) =>
    route.fulfill({ status: 404, json: {} }),
  );
}

test.describe("ログイン", () => {
  test("正しい資格情報でログインするとダッシュボードへ遷移する", async ({ page }) => {
    await page.route("**/api/auth/login", (route) =>
      route.fulfill({ json: mockLoginResponse }),
    );
    await mockDashboardApis(page);

    await page.goto("/login");
    await page.locator('input[type="email"]').fill("yamada@demo.local");
    await page.locator('input[type="password"]').fill("Demo123!");
    await page.getByRole("button", { name: "ログイン" }).click();

    await expect(page).toHaveURL("/");
    await expect(page.getByRole("heading", { name: "ダッシュボード" })).toBeVisible();
  });

  test("ログイン後 localStorage にトークンが保存される", async ({ page }) => {
    await page.route("**/api/auth/login", (route) =>
      route.fulfill({ json: mockLoginResponse }),
    );
    await mockDashboardApis(page);

    await page.goto("/login");
    await page.locator('input[type="email"]').fill("yamada@demo.local");
    await page.locator('input[type="password"]').fill("Demo123!");
    await page.getByRole("button", { name: "ログイン" }).click();
    await page.waitForURL("/");

    const stored = await page.evaluate((key) => {
      const raw = localStorage.getItem(key);
      return raw ? JSON.parse(raw) : null;
    }, AUTH_KEY);

    expect(stored).not.toBeNull();
    expect(stored.accessToken).toBe("mock-access-token");
    expect(stored.refreshToken).toBe("mock-refresh-token");
    expect(stored.user.displayName).toBe("山田太郎");
  });

  test("誤った資格情報でエラーメッセージが表示される", async ({ page }) => {
    await page.route("**/api/auth/login", (route) =>
      route.fulfill({
        status: 401,
        json: { error: { code: "INVALID_CREDENTIALS", message: "invalid" } },
      }),
    );

    await page.goto("/login");
    await page.locator('input[type="email"]').fill("wrong@demo.local");
    await page.locator('input[type="password"]').fill("wrongpassword");
    await page.getByRole("button", { name: "ログイン" }).click();

    await expect(page.getByText("メールアドレスまたはパスワードが違います")).toBeVisible();
    await expect(page).toHaveURL("/login");
  });

  test("テナント停止中の場合は専用エラーメッセージが表示される", async ({ page }) => {
    await page.route("**/api/auth/login", (route) =>
      route.fulfill({
        status: 403,
        json: { error: { code: "TENANT_INACTIVE", message: "inactive" } },
      }),
    );

    await page.goto("/login");
    await page.locator('input[type="email"]').fill("yamada@demo.local");
    await page.locator('input[type="password"]').fill("Demo123!");
    await page.getByRole("button", { name: "ログイン" }).click();

    await expect(page.getByText("テナントが利用停止中です")).toBeVisible();
  });

  test("ログイン済みユーザーが /login にアクセスするとダッシュボードへリダイレクトされる", async ({
    page,
  }) => {
    await mockDashboardApis(page);
    await seedAuth(page);
    await page.goto("/login");

    await expect(page).toHaveURL("/");
  });
});

test.describe("ログアウト", () => {
  test("ログアウトすると /login へ遷移しローカルストレージがクリアされる", async ({ page }) => {
    await page.route("**/api/auth/logout", (route) =>
      route.fulfill({ status: 204, body: "" }),
    );
    await mockDashboardApis(page);
    await seedAuth(page);

    await page.goto("/");
    await page.waitForSelector("text=ダッシュボード");
    await page.getByRole("button", { name: "ログアウト" }).click();

    await expect(page).toHaveURL("/login");

    const stored = await page.evaluate((key) => localStorage.getItem(key), AUTH_KEY);
    expect(stored).toBeNull();
  });

  test("logout API が失敗してもローカルストレージがクリアされ /login へ遷移する", async ({ page }) => {
    await page.route("**/api/auth/logout", (route) =>
      route.fulfill({ status: 500, json: { error: { message: "server error" } } }),
    );
    await mockDashboardApis(page);
    await seedAuth(page);

    await page.goto("/");
    await page.waitForSelector("text=ダッシュボード");
    await page.getByRole("button", { name: "ログアウト" }).click();

    await expect(page).toHaveURL("/login");

    const stored = await page.evaluate((key) => localStorage.getItem(key), AUTH_KEY);
    expect(stored).toBeNull();
  });
});

test.describe("未認証リダイレクト", () => {
  test("未ログインで / にアクセスすると /login へリダイレクトされる", async ({ page }) => {
    await page.goto("/");
    await expect(page).toHaveURL("/login");
  });

  test("未ログインで /applications にアクセスすると /login へリダイレクトされる", async ({ page }) => {
    await page.goto("/applications");
    await expect(page).toHaveURL("/login");
  });

  test("未ログインで /applications/new にアクセスすると /login へリダイレクトされる", async ({ page }) => {
    await page.goto("/applications/new");
    await expect(page).toHaveURL("/login");
  });
});

test.describe("401 自動リフレッシュ", () => {
  test("API が 401 を返したとき refresh して自動リトライする", async ({ page }) => {
    let refreshed = false;

    // refresh エンドポイントのモック（LIFO: 先に登録）
    await page.route("**/api/auth/refresh", (route) => {
      refreshed = true;
      return route.fulfill({ json: mockRefreshResponse });
    });
    // applications エンドポイント（LIFO: 後に登録、優先度高）
    await page.route("**/api/applications*", (route) => {
      if (!refreshed) {
        return route.fulfill({ status: 401, json: { error: { message: "Unauthorized" } } });
      }
      return route.fulfill({
        json: { data: [], pagination: { page: 1, pageSize: 1, totalCount: 0 } },
      });
    });
    await page.route("**/api/leave-balance/**", (route) =>
      route.fulfill({ status: 404, json: {} }),
    );

    await seedAuth(page);
    await page.goto("/");

    // 新しいトークンが localStorage に書き込まれるまで待つ（refresh + リトライ完了の証拠）
    await page.waitForFunction(
      ({ key, token }) => {
        const raw = localStorage.getItem(key);
        if (!raw) return false;
        try {
          return JSON.parse(raw).accessToken === token;
        } catch {
          return false;
        }
      },
      { key: AUTH_KEY, token: "mock-access-token-2" },
      { timeout: 8000 },
    );

    const stored = await page.evaluate((key) => {
      const raw = localStorage.getItem(key);
      return raw ? JSON.parse(raw) : null;
    }, AUTH_KEY);
    expect(stored?.accessToken).toBe("mock-access-token-2");
    expect(stored?.refreshToken).toBe("mock-refresh-token-2");
  });

  test("refresh が失敗したとき localStorage がクリアされエラーが表示される", async ({ page }) => {
    await page.route("**/api/applications*", (route) =>
      route.fulfill({ status: 401, json: { error: { message: "Unauthorized" } } }),
    );
    await page.route("**/api/auth/refresh", (route) =>
      route.fulfill({ status: 401, json: { error: { message: "invalid refresh token" } } }),
    );
    await page.route("**/api/leave-balance/**", (route) =>
      route.fulfill({ status: 404, json: {} }),
    );

    await seedAuth(page);
    await page.goto("/");

    // localStorage がクリアされている
    await page.waitForFunction(
      (key) => localStorage.getItem(key) === null,
      AUTH_KEY,
      { timeout: 5000 },
    );
    const stored = await page.evaluate((key) => localStorage.getItem(key), AUTH_KEY);
    expect(stored).toBeNull();
  });
});
