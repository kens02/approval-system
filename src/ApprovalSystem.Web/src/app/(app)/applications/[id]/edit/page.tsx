"use client";

import { useParams, useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import {
  LeaveApplicationPayload,
  getApplication,
  submitApplication,
  updateLeaveApplication,
} from "@/lib/api/applications";
import { ApplicationDetail } from "@/lib/api/types";
import {
  LeaveApplicationForm,
  LeaveApplicationFormValue,
  initialLeaveValue,
} from "@/components/LeaveApplicationForm";
import { useToast } from "@/components/Toast";

export default function EditApplicationPage() {
  const params = useParams<{ id: string }>();
  const router = useRouter();
  const toast = useToast();
  const [detail, setDetail] = useState<ApplicationDetail | null>(null);
  const [initialValue, setInitialValue] = useState<LeaveApplicationFormValue>(initialLeaveValue);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    async function load() {
      try {
        const d = await getApplication(params.id);
        if (cancelled) return;
        if (d.status !== "Draft" && d.status !== "Rejected") {
          setError(`ステータス「${d.status}」の申請は編集できません`);
        }
        setDetail(d);
        if (d.leave) {
          setInitialValue({
            takeUnit: d.leave.takeUnit,
            dateFrom: d.leave.dateFrom,
            dateTo: d.leave.dateTo,
            timeFrom: d.leave.timeFrom?.slice(0, 5) ?? "09:00",
            timeTo: d.leave.timeTo?.slice(0, 5) ?? "10:00",
            reason: "",
            remarks: "",
          });
        }
      } catch (e) {
        if (!cancelled) setError((e as Error).message);
      }
    }
    load();
    return () => {
      cancelled = true;
    };
  }, [params.id]);

  async function save(payload: LeaveApplicationPayload) {
    setBusy(true);
    try {
      await updateLeaveApplication(params.id, payload);
      toast.show("更新しました", "success");
      router.push(`/applications/${params.id}`);
    } finally {
      setBusy(false);
    }
  }

  async function saveAndSubmit(payload: LeaveApplicationPayload) {
    setBusy(true);
    try {
      await updateLeaveApplication(params.id, payload);
      const submitted = await submitApplication(params.id);
      toast.show(`提出しました（${submitted.applicationNumber}）`, "success");
      router.push(`/applications/${params.id}`);
    } finally {
      setBusy(false);
    }
  }

  if (error) {
    return (
      <div className="px-6">
        <p className="text-sm text-red-600 mb-2">{error}</p>
        <button
          onClick={() => router.push(`/applications/${params.id}`)}
          className="text-sm text-blue-700 hover:underline"
        >
          ← 詳細に戻る
        </button>
      </div>
    );
  }

  if (!detail) {
    return <div className="px-6 text-sm text-gray-500">読み込み中...</div>;
  }

  return (
    <div className="px-6">
      <h2 className="text-xl font-semibold mb-1">申請編集</h2>
      <p className="text-sm text-gray-600 mb-4">
        {detail.applicationNumber || "(未採番)"} / ステータス: {detail.status}
      </p>
      <LeaveApplicationForm
        initial={initialValue}
        busy={busy}
        primaryLabel="提出"
        secondaryLabel="保存のみ"
        onPrimary={saveAndSubmit}
        onSecondary={save}
        onCancel={() => router.push(`/applications/${params.id}`)}
      />
    </div>
  );
}
