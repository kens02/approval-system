"use client";

import { FormEvent, useState } from "react";
import { useRouter } from "next/navigation";
import { createTenant } from "@/lib/api/tenants";
import { SystemAdminGuard } from "@/components/SystemAdminGuard";
import { useToast } from "@/components/Toast";

export default function NewTenantPage() {
  return (
    <SystemAdminGuard>
      <Inner />
    </SystemAdminGuard>
  );
}

function Inner() {
  const router = useRouter();
  const toast = useToast();

  const [code, setCode] = useState("");
  const [name, setName] = useState("");
  const [adminEmail, setAdminEmail] = useState("");
  const [adminName, setAdminName] = useState("");
  const [adminPassword, setAdminPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function localValidate(): string | null {
    if (!code.trim() || code.length > 50) return "コードは1〜50文字で入力してください";
    if (!name.trim() || name.length > 100) return "名称は1〜100文字で入力してください";
    if (!adminEmail.includes("@")) return "管理者メールが不正です";
    if (!adminName.trim()) return "管理者表示名は必須です";
    if (adminPassword.length < 6) return "パスワードは6文字以上で入力してください";
    return null;
  }

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    const err = localValidate();
    if (err) {
      setError(err);
      return;
    }
    setError(null);
    setBusy(true);
    try {
      await createTenant({
        code,
        name,
        initialAdmin: {
          email: adminEmail,
          displayName: adminName,
          password: adminPassword,
        },
      });
      toast.show("テナントを作成しました", "success");
      router.push("/admin/tenants");
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div>
      <h3 className="text-base font-semibold mb-4">新規テナント</h3>
      <form onSubmit={handleSubmit} className="bg-white border border-gray-200 rounded p-6 max-w-2xl">
        <p className="text-xs text-gray-600 mb-4">
          テナントを新規作成すると、初期管理者ユーザー（時間管理者ロール）が同時に登録されます。
        </p>

        <div className="grid grid-cols-2 gap-4 text-sm">
          <Field label="コード *">
            <input
              type="text"
              value={code}
              onChange={(e) => setCode(e.target.value)}
              placeholder="acme"
              className="w-full border border-gray-300 rounded px-2 py-1 font-mono"
            />
          </Field>
          <Field label="名称 *">
            <input
              type="text"
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="株式会社ACME"
              className="w-full border border-gray-300 rounded px-2 py-1"
            />
          </Field>
        </div>

        <h4 className="text-sm font-semibold mt-6 mb-2">初期管理者</h4>
        <div className="grid grid-cols-2 gap-4 text-sm">
          <Field label="メール *" wide>
            <input
              type="email"
              value={adminEmail}
              onChange={(e) => setAdminEmail(e.target.value)}
              className="w-full border border-gray-300 rounded px-2 py-1"
            />
          </Field>
          <Field label="表示名 *">
            <input
              type="text"
              value={adminName}
              onChange={(e) => setAdminName(e.target.value)}
              className="w-full border border-gray-300 rounded px-2 py-1"
            />
          </Field>
          <Field label="初期パスワード *">
            <input
              type="password"
              value={adminPassword}
              onChange={(e) => setAdminPassword(e.target.value)}
              className="w-full border border-gray-300 rounded px-2 py-1"
            />
          </Field>
        </div>

        {error && <p className="text-sm text-red-600 mt-3">{error}</p>}

        <div className="flex gap-2 mt-6">
          <button
            type="submit"
            disabled={busy}
            className="px-4 py-2 text-sm bg-gray-900 text-white rounded hover:bg-gray-800 disabled:opacity-50"
          >
            {busy ? "作成中..." : "作成"}
          </button>
          <button
            type="button"
            disabled={busy}
            onClick={() => router.push("/admin/tenants")}
            className="px-4 py-2 text-sm border border-gray-300 rounded hover:bg-gray-100 disabled:opacity-50"
          >
            キャンセル
          </button>
        </div>
      </form>
    </div>
  );
}

function Field({ label, wide, children }: { label: string; wide?: boolean; children: React.ReactNode }) {
  return (
    <label className={`block ${wide ? "col-span-2" : ""}`}>
      <span className="block text-xs text-gray-500 mb-1">{label}</span>
      {children}
    </label>
  );
}
