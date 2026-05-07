"use client";

import { useParams, useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { getRoute, updateRoute, RoutePayload } from "@/lib/api/approvalRoutes";
import { UserListItem, listUsers } from "@/lib/api/users";
import { RouteForm, RouteFormValue, newRouteFormValue } from "@/components/RouteForm";
import { useToast } from "@/components/Toast";

export default function EditRoutePage() {
  const params = useParams<{ id: string }>();
  const router = useRouter();
  const toast = useToast();
  const [initial, setInitial] = useState<RouteFormValue | null>(null);
  const [users, setUsers] = useState<UserListItem[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    async function load() {
      try {
        const [route, usersRes] = await Promise.all([
          getRoute(params.id),
          listUsers({ isActive: true, page: 1, pageSize: 200 }),
        ]);
        if (cancelled) return;
        setUsers(usersRes.data);
        setInitial({
          ...newRouteFormValue(),
          name: route.name,
          applicantUserId: route.applicantUserId,
          steps: route.steps.map((s) => ({
            stepOrder: s.stepOrder,
            stepType: s.stepType,
            assigneeUserId: s.assigneeUserId,
          })),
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

  async function handleUpdate(payload: RoutePayload) {
    setBusy(true);
    try {
      await updateRoute(params.id, payload);
      toast.show("ルートを更新しました", "success");
      router.push("/admin/routes");
    } finally {
      setBusy(false);
    }
  }

  if (error) {
    return (
      <div>
        <p className="text-sm text-red-600">{error}</p>
        <button onClick={() => router.push("/admin/routes")} className="text-sm text-blue-700 hover:underline">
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
      <h3 className="text-base font-semibold mb-4">ルート編集</h3>
      <RouteForm
        initial={initial}
        users={users}
        busy={busy}
        onSubmit={handleUpdate}
        onCancel={() => router.push("/admin/routes")}
      />
    </div>
  );
}
