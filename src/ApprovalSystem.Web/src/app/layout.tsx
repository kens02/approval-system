import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "承認決裁システム",
  description: "Approval & Decision System",
};

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="ja">
      <body className="antialiased">{children}</body>
    </html>
  );
}
