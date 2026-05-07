"use client";

import { useRouter } from "next/navigation";
import { useEffect } from "react";
import { useAuth } from "@/lib/auth/AuthContext";

export function AdminGuard({ children }: { children: React.ReactNode }) {
  const { user, isReady } = useAuth();
  const router = useRouter();

  const isAdmin =
    !!user && (user.roles.includes("TimeManager") || user.isSystemAdmin);

  useEffect(() => {
    if (isReady && user && !isAdmin) {
      router.replace("/");
    }
  }, [isReady, user, isAdmin, router]);

  if (!isReady) return null;
  if (!user || !isAdmin) {
    return (
      <div className="px-6 text-sm text-gray-500">
        管理者権限が必要です。
      </div>
    );
  }
  return <>{children}</>;
}
