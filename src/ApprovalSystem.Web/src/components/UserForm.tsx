"use client";

import { FormEvent, useEffect, useState } from "react";

const ROLE_OPTIONS = [
  "Applicant",
  "Approver",
  "Decider",
  "Consultor",
  "TimeManager",
] as const;

export interface UserFormValue {
  nameLast: string;
  nameFirst: string;
  displayName: string;
  email: string;
  department: string;
  roles: string[];
  isActive: boolean;
  password: string;       // 新規時は必須、編集時は空なら無変更
}

export const newUserFormValue = (): UserFormValue => ({
  nameLast: "",
  nameFirst: "",
  displayName: "",
  email: "",
  department: "",
  roles: ["Applicant"],
  isActive: true,
  password: "",
});

interface Props {
  initial: UserFormValue;
  mode: "create" | "edit";
  busy?: boolean;
  onSubmit: (v: UserFormValue) => Promise<void>;
  onCancel: () => void;
}

export function UserForm({ initial, mode, busy, onSubmit, onCancel }: Props) {
  const [v, setV] = useState<UserFormValue>(initial);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => setV(initial), [initial]);

  function toggleRole(role: string) {
    setV((prev) => ({
      ...prev,
      roles: prev.roles.includes(role)
        ? prev.roles.filter((r) => r !== role)
        : [...prev.roles, role],
    }));
  }

  function localValidate(): string | null {
    if (!v.nameLast || !v.nameFirst || !v.displayName) return "氏名項目は必須です";
    if (!v.email.includes("@")) return "メールアドレスが不正です";
    if (mode === "create" && v.password.length < 6) return "パスワードは6文字以上で入力してください";
    if (mode === "edit" && v.password.length > 0 && v.password.length < 6) return "新しいパスワードは6文字以上で入力してください";
    if (v.roles.length === 0) return "ロールを1つ以上選択してください";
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
    try {
      await onSubmit(v);
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <form onSubmit={handleSubmit} className="bg-white border border-gray-200 rounded p-6 max-w-3xl">
      <div className="grid grid-cols-2 gap-4 text-sm">
        <Field label="姓 *">
          <Input value={v.nameLast} onChange={(s) => setV({ ...v, nameLast: s })} />
        </Field>
        <Field label="名 *">
          <Input value={v.nameFirst} onChange={(s) => setV({ ...v, nameFirst: s })} />
        </Field>
        <Field label="表示名 *">
          <Input value={v.displayName} onChange={(s) => setV({ ...v, displayName: s })} />
        </Field>
        <Field label="所属">
          <Input value={v.department} onChange={(s) => setV({ ...v, department: s })} />
        </Field>
        <Field label="メールアドレス *" wide>
          <Input type="email" value={v.email} onChange={(s) => setV({ ...v, email: s })} />
        </Field>
        <Field label={mode === "create" ? "初期パスワード *" : "新しいパスワード（変更時のみ）"} wide>
          <Input
            type="password"
            value={v.password}
            onChange={(s) => setV({ ...v, password: s })}
          />
        </Field>
      </div>

      <div className="mt-4">
        <p className="text-sm text-gray-700 mb-1">ロール</p>
        <div className="flex flex-wrap gap-3">
          {ROLE_OPTIONS.map((r) => (
            <label key={r} className="text-sm flex items-center gap-1">
              <input
                type="checkbox"
                checked={v.roles.includes(r)}
                onChange={() => toggleRole(r)}
              />
              {r}
            </label>
          ))}
        </div>
      </div>

      {mode === "edit" && (
        <div className="mt-4">
          <label className="text-sm flex items-center gap-2">
            <input
              type="checkbox"
              checked={v.isActive}
              onChange={() => setV({ ...v, isActive: !v.isActive })}
            />
            有効
          </label>
        </div>
      )}

      {error && <p className="text-sm text-red-600 mt-3">{error}</p>}

      <div className="flex gap-2 mt-6">
        <button
          type="submit"
          disabled={busy}
          className="px-4 py-2 text-sm bg-gray-900 text-white rounded hover:bg-gray-800 disabled:opacity-50"
        >
          {busy ? "保存中..." : "保存"}
        </button>
        <button
          type="button"
          disabled={busy}
          onClick={onCancel}
          className="px-4 py-2 text-sm border border-gray-300 rounded hover:bg-gray-100 disabled:opacity-50"
        >
          キャンセル
        </button>
      </div>
    </form>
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

function Input({
  type = "text",
  value,
  onChange,
}: { type?: string; value: string; onChange: (s: string) => void }) {
  return (
    <input
      type={type}
      value={value}
      onChange={(e) => onChange(e.target.value)}
      className="w-full border border-gray-300 rounded px-2 py-1 text-sm"
    />
  );
}
