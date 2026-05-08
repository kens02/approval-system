import { tokenStorage } from "@/lib/auth/tokenStorage";
import { ApiError, ApiErrorBody } from "./types";

const API_BASE = process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5000";

export interface RequestOptions {
  method?: "GET" | "POST" | "PUT" | "DELETE";
  body?: unknown;
  query?: Record<string, string | number | undefined>;
  signal?: AbortSignal;
  /** refresh/logout エンドポイント自身から呼ぶときは true にしてリトライ無限ループを防ぐ */
  _skipRefresh?: boolean;
}

// 同時に複数の 401 が来たとき refresh を 1 回だけ呼ぶためのシングルトン Promise
let _pendingRefresh: Promise<boolean> | null = null;

async function tryRefresh(): Promise<boolean> {
  if (_pendingRefresh) return _pendingRefresh;

  _pendingRefresh = (async () => {
    try {
      const stored = tokenStorage.read();
      if (!stored?.refreshToken) return false;

      const url = `${API_BASE}/api/auth/refresh`;
      const res = await fetch(url, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ refreshToken: stored.refreshToken }),
      });
      if (!res.ok) {
        tokenStorage.clear();
        return false;
      }
      const json = (await res.json()) as { data: { accessToken: string; expiresInSeconds: number; refreshToken: string } };
      tokenStorage.write({
        accessToken: json.data.accessToken,
        expiresAt: Date.now() + json.data.expiresInSeconds * 1000,
        refreshToken: json.data.refreshToken,
        user: stored.user,
      });
      return true;
    } catch {
      tokenStorage.clear();
      return false;
    } finally {
      _pendingRefresh = null;
    }
  })();

  return _pendingRefresh;
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const { method = "GET", body, query, signal, _skipRefresh = false } = options;
  const url = new URL(`${API_BASE}${path}`);
  if (query) {
    for (const [k, v] of Object.entries(query)) {
      if (v !== undefined && v !== null && v !== "") {
        url.searchParams.set(k, String(v));
      }
    }
  }

  const buildHeaders = (): Record<string, string> => {
    const headers: Record<string, string> = { "Content-Type": "application/json" };
    const token = tokenStorage.read()?.accessToken;
    if (token) headers["Authorization"] = `Bearer ${token}`;
    return headers;
  };

  const res = await fetch(url.toString(), {
    method,
    headers: buildHeaders(),
    body: body === undefined ? undefined : JSON.stringify(body),
    signal,
  });

  // 401 かつリトライ許可の場合、リフレッシュを試みて 1 回だけ再送
  if (res.status === 401 && !_skipRefresh) {
    const refreshed = await tryRefresh();
    if (refreshed) {
      const retryRes = await fetch(url.toString(), {
        method,
        headers: buildHeaders(),
        body: body === undefined ? undefined : JSON.stringify(body),
        signal,
      });

      if (retryRes.status === 204) return undefined as T;
      const retryText = await retryRes.text();
      const retryJson = retryText ? (JSON.parse(retryText) as unknown) : null;
      if (!retryRes.ok) {
        const err = (retryJson as ApiErrorBody)?.error;
        if (retryRes.status === 401) tokenStorage.clear();
        throw new ApiError(retryRes.status, err?.code, err?.message ?? `HTTP ${retryRes.status}`);
      }
      return retryJson as T;
    }
    // リフレッシュ失敗 → ストレージは tryRefresh 内でクリア済み
    throw new ApiError(401, undefined, "Unauthorized");
  }

  if (res.status === 204) {
    return undefined as T;
  }

  const text = await res.text();
  const json = text ? (JSON.parse(text) as unknown) : null;

  if (!res.ok) {
    const err = (json as ApiErrorBody)?.error;
    if (res.status === 401) {
      tokenStorage.clear();
    }
    throw new ApiError(res.status, err?.code, err?.message ?? `HTTP ${res.status}`);
  }

  return json as T;
}
