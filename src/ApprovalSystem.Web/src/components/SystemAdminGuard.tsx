"use client";

import { useRouter } from "next/navigation";
import { useEffect } from "react";
import { useAuth } from "@/lib/auth/AuthContext";

export function SystemAdminGuard({ children }: { children: React.ReactNode }) {
  const { user, isReady } = useAuth();
  const router = useRouter();

  useEffect(() => {
    if (isReady && user && !user.isSystemAdmin) {
      router.replace("/");
    }
  }, [isReady, user, router]);

  if (!isReady) return null;
  if (!user || !user.isSystemAdmin) {
    return (
      <div className="px-6 text-sm text-gray-500">
        システム管理者権限が必要です。
      </div>
    );
  }
  return <>{children}</>;
}
