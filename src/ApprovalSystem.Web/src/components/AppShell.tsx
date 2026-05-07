"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useAuth } from "@/lib/auth/AuthContext";

export function AppShell({ children }: { children: React.ReactNode }) {
  const { user, logout } = useAuth();
  const pathname = usePathname();

  const isAdmin =
    !!user && (user.roles.includes("TimeManager") || user.isSystemAdmin);

  const navItems = [
    { href: "/", label: "ダッシュボード" },
    { href: "/applications", label: "申請一覧" },
    { href: "/balance", label: "残日数" },
    { href: "/statistics", label: "統計" },
    ...(isAdmin ? [{ href: "/admin/users", label: "管理" }] : []),
  ];

  return (
    <div className="min-h-screen flex flex-col bg-gray-50">
      <header className="bg-white border-b border-gray-200">
        <div className="max-w-6xl mx-auto px-6 py-4 flex items-center justify-between">
          <h1 className="text-lg font-semibold">承認決裁システム</h1>
          <div className="flex items-center gap-4 text-sm">
            <span className="text-gray-700">{user?.displayName}</span>
            <button
              onClick={logout}
              className="px-3 py-1 border border-gray-300 rounded text-gray-700 hover:bg-gray-100"
            >
              ログアウト
            </button>
          </div>
        </div>
      </header>
      <div className="max-w-6xl mx-auto w-full flex-1 flex">
        <nav className="w-48 py-6 pr-6">
          <ul className="space-y-1">
            {navItems.map((item) => {
              const active =
                item.href === "/"
                  ? pathname === "/"
                  : pathname?.startsWith(item.href);
              return (
                <li key={item.href}>
                  <Link
                    href={item.href}
                    className={`block px-3 py-2 rounded text-sm ${
                      active ? "bg-gray-200 font-medium" : "text-gray-700 hover:bg-gray-100"
                    }`}
                  >
                    {item.label}
                  </Link>
                </li>
              );
            })}
          </ul>
        </nav>
        <main className="flex-1 py-6">{children}</main>
      </div>
    </div>
  );
}
