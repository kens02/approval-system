import { tokenStorage } from "@/lib/auth/tokenStorage";

const API_BASE = process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5000";

// PDF は Bearer 付きで取得 → blob → URL.createObjectURL でダウンロードする
async function downloadPdf(path: string, filename: string): Promise<void> {
  const token = tokenStorage.read()?.accessToken;
  const headers: Record<string, string> = {};
  if (token) headers["Authorization"] = `Bearer ${token}`;

  const res = await fetch(`${API_BASE}${path}`, { headers });
  if (!res.ok) {
    throw new Error(`PDF download failed: ${res.status}`);
  }
  const blob = await res.blob();
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  document.body.removeChild(a);
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export interface PrintListParams {
  period?: "fiscal" | "calendar";
  year?: number;
  applicantId?: string;
  status?: string;
}

export async function downloadListPdf(params: PrintListParams = {}): Promise<void> {
  const url = new URL(`${API_BASE}/api/print/list`);
  url.searchParams.set("format", "pdf");
  if (params.period) url.searchParams.set("period", params.period);
  if (params.year) url.searchParams.set("year", String(params.year));
  if (params.applicantId) url.searchParams.set("applicantId", params.applicantId);
  if (params.status) url.searchParams.set("status", params.status);

  const path = url.pathname + url.search;
  const ts = new Date().toISOString().slice(0, 19).replace(/[:T]/g, "");
  await downloadPdf(path, `applications-${ts}.pdf`);
}

export async function downloadFormPdf(applicationId: string): Promise<void> {
  await downloadPdf(
    `/api/print/form/${applicationId}?format=pdf`,
    `application-${applicationId}.pdf`,
  );
}
