"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import { loginRequest, logoutRequest } from "@/lib/api/auth";
import { LoginUser } from "@/lib/api/types";
import { StoredAuth, tokenStorage } from "./tokenStorage";

interface AuthState {
  user: LoginUser | null;
  isReady: boolean;
  login: (email: string, password: string, tenantCode?: string) => Promise<void>;
  logout: () => Promise<void>;
}

const AuthContext = createContext<AuthState | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const router = useRouter();
  const [user, setUser] = useState<LoginUser | null>(null);
  const [isReady, setIsReady] = useState(false);

  useEffect(() => {
    const stored = tokenStorage.read();
    setUser(stored?.user ?? null);
    setIsReady(true);
  }, []);

  const login = useCallback(
    async (email: string, password: string, tenantCode?: string) => {
      const res = await loginRequest(email, password, tenantCode);
      const stored: StoredAuth = {
        accessToken: res.accessToken,
        expiresAt: Date.now() + res.expiresInSeconds * 1000,
        refreshToken: res.refreshToken,
        user: res.user,
      };
      tokenStorage.write(stored);
      setUser(res.user);
    },
    [],
  );

  const logout = useCallback(async () => {
    const stored = tokenStorage.read();
    if (stored?.refreshToken) {
      try {
        await logoutRequest(stored.refreshToken);
      } catch {
        // ベストエフォート: API 失敗でもローカルは必ずクリアする
      }
    }
    tokenStorage.clear();
    setUser(null);
    router.push("/login");
  }, [router]);

  const value = useMemo(() => ({ user, isReady, login, logout }), [user, isReady, login, logout]);

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used within AuthProvider");
  return ctx;
}
