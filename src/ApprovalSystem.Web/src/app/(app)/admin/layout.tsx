"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { AdminGuard } from "@/components/AdminGuard";

const tabs = [
  { href: "/admin/users", label: "ユーザー" },
  { href: "/admin/routes", label: "決裁ルート" },
  { href: "/admin/email-templates", label: "メールテンプレート" },
  { href: "/admin/email-logs", label: "メール送信ログ" },
  { href: "/admin/system-settings", label: "システム設定" },
];

export default function AdminLayout({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  return (
    <AdminGuard>
      <div className="px-6">
        <h2 className="text-xl font-semibold mb-4">管理</h2>
        <nav className="border-b border-gray-200 mb-6">
          <ul className="flex gap-1 -mb-px">
            {tabs.map((t) => {
              const active = pathname?.startsWith(t.href);
              return (
                <li key={t.href}>
                  <Link
                    href={t.href}
                    className={`block px-4 py-2 text-sm border-b-2 ${
                      active
                        ? "border-gray-900 text-gray-900 font-medium"
                        : "border-transparent text-gray-600 hover:text-gray-900"
                    }`}
                  >
                    {t.label}
                  </Link>
                </li>
              );
            })}
          </ul>
        </nav>
        <div>{children}</div>
      </div>
    </AdminGuard>
  );
}
