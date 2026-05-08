import { LoginUser } from "@/lib/api/types";

// localStorage 保存はサーバ側 SSR では使えないので window ガード必須。
// XSS 対策（CSP / DOMPurify 等）は別途整備すること。
const KEY = "approval-system.auth";

export interface StoredAuth {
  accessToken: string;
  expiresAt: number; // unix epoch ms
  refreshToken: string;
  user: LoginUser;
}

export const tokenStorage = {
  read(): StoredAuth | null {
    if (typeof window === "undefined") return null;
    const raw = window.localStorage.getItem(KEY);
    if (!raw) return null;
    try {
      const stored = JSON.parse(raw) as StoredAuth;
      if (stored.expiresAt < Date.now()) {
        window.localStorage.removeItem(KEY);
        return null;
      }
      return stored;
    } catch {
      window.localStorage.removeItem(KEY);
      return null;
    }
  },
  write(auth: StoredAuth): void {
    if (typeof window === "undefined") return;
    window.localStorage.setItem(KEY, JSON.stringify(auth));
  },
  clear(): void {
    if (typeof window === "undefined") return;
    window.localStorage.removeItem(KEY);
  },
};
