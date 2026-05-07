"use client";

import { useParams, useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { getUser, updateUser } from "@/lib/api/users";
import { UserForm, UserFormValue, newUserFormValue } from "@/components/UserForm";
import { useToast } from "@/components/Toast";

export default function EditUserPage() {
  const params = useParams<{ id: string }>();
  const router = useRouter();
  const toast = useToast();
  const [initial, setInitial] = useState<UserFormValue | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    async function load() {
      try {
        const u = await getUser(params.id);
        if (cancelled) return;
        setInitial({
          ...newUserFormValue(),
          nameLast: u.nameLast,
          nameFirst: u.nameFirst,
          displayName: u.displayName,
          email: u.email,
          department: u.department ?? "",
          roles: u.roles,
          isActive: u.isActive,
          password: "",
        });
      } catch (e) {
        if (!cancelled) setError((e as Error).message);
      }
    }
    void load();
    return () => {
      cancelled = true;
    };
  }, [params.id]);

  async function handleUpdate(v: UserFormValue) {
    setBusy(true);
    try {
      await updateUser(params.id, {
        nameLast: v.nameLast,
        nameFirst: v.nameFirst,
        displayName: v.displayName,
        email: v.email,
        department: v.department || null,
        roles: v.roles,
        isActive: v.isActive,
        password: v.password.length > 0 ? v.password : undefined,
      });
      toast.show("ユーザーを更新しました", "success");
      router.push("/admin/users");
    } finally {
      setBusy(false);
    }
  }

  if (error) {
    return (
      <div>
        <p className="text-sm text-red-600">{error}</p>
        <button
          onClick={() => router.push("/admin/users")}
          className="text-sm text-blue-700 hover:underline"
        >
          ← 一覧に戻る
        </button>
      </div>
    );
  }
  if (!initial) {
    return <div className="text-sm text-gray-500">読み込み中...</div>;
  }

  return (
    <div>
      <h3 className="text-base font-semibold mb-4">ユーザー編集</h3>
      <UserForm
        initial={initial}
        mode="edit"
        busy={busy}
        onSubmit={handleUpdate}
        onCancel={() => router.push("/admin/users")}
      />
    </div>
  );
}
