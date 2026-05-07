"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import {
  LeaveApplicationPayload,
  createLeaveApplication,
  submitApplication,
} from "@/lib/api/applications";
import {
  LeaveApplicationForm,
  initialLeaveValue,
} from "@/components/LeaveApplicationForm";
import { useToast } from "@/components/Toast";

export default function NewApplicationPage() {
  const router = useRouter();
  const toast = useToast();
  const [busy, setBusy] = useState(false);

  async function saveDraft(payload: LeaveApplicationPayload) {
    setBusy(true);
    try {
      const created = await createLeaveApplication(payload);
      toast.show("下書きを保存しました", "success");
      router.push(`/applications/${created.id}`);
    } finally {
      setBusy(false);
    }
  }

  async function submitNew(payload: LeaveApplicationPayload) {
    setBusy(true);
    try {
      const created = await createLeaveApplication(payload);
      const submitted = await submitApplication(created.id);
      toast.show(`申請を提出しました（${submitted.applicationNumber}）`, "success");
      router.push(`/applications/${created.id}`);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="px-6">
      <h2 className="text-xl font-semibold mb-4">新規申請</h2>
      <LeaveApplicationForm
        initial={initialLeaveValue}
        busy={busy}
        primaryLabel="提出"
        secondaryLabel="下書き保存"
        onPrimary={submitNew}
        onSecondary={saveDraft}
        onCancel={() => router.push("/applications")}
      />
    </div>
  );
}
