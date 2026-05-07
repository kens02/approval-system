"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { createRoute, RoutePayload } from "@/lib/api/approvalRoutes";
import { UserListItem, listUsers } from "@/lib/api/users";
import { RouteForm, newRouteFormValue } from "@/components/RouteForm";
import { useToast } from "@/components/Toast";

export default function NewRoutePage() {
  const router = useRouter();
  const toast = useToast();
  const [users, setUsers] = useState<UserListItem[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    async function load() {
      try {
        const res = await listUsers({ isActive: true, page: 1, pageSize: 200 });
        if (!cancelled) setUsers(res.data);
      } catch (e) {
        if (!cancelled) setError((e as Error).message);
      }
    }
    void load();
    return () => {
      cancelled = true;
    };
  }, []);

  async function handleCreate(payload: RoutePayload) {
    setBusy(true);
    try {
      await createRoute(payload);
      toast.show("ルートを作成しました", "success");
      router.push("/admin/routes");
    } finally {
      setBusy(false);
    }
  }

  if (error) return <p className="text-sm text-red-600">{error}</p>;

  return (
    <div>
      <h3 className="text-base font-semibold mb-4">新規ルート</h3>
      <RouteForm
        initial={newRouteFormValue()}
        users={users}
        busy={busy}
        onSubmit={handleCreate}
        onCancel={() => router.push("/admin/routes")}
      />
    </div>
  );
}
