"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { createUser } from "@/lib/api/users";
import { UserForm, UserFormValue, newUserFormValue } from "@/components/UserForm";
import { useToast } from "@/components/Toast";

export default function NewUserPage() {
  const router = useRouter();
  const toast = useToast();
  const [busy, setBusy] = useState(false);

  async function handleCreate(v: UserFormValue) {
    setBusy(true);
    try {
      await createUser({
        nameLast: v.nameLast,
        nameFirst: v.nameFirst,
        displayName: v.displayName,
        email: v.email,
        department: v.department || null,
        roles: v.roles,
        password: v.password,
      });
      toast.show("ユーザーを作成しました", "success");
      router.push("/admin/users");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div>
      <h3 className="text-base font-semibold mb-4">新規ユーザー</h3>
      <UserForm
        initial={newUserFormValue()}
        mode="create"
        busy={busy}
        onSubmit={handleCreate}
        onCancel={() => router.push("/admin/users")}
      />
    </div>
  );
}
