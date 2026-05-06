export default function Home() {
  return (
    <main className="flex min-h-screen flex-col items-center justify-center p-8">
      <div className="max-w-2xl w-full">
        <h1 className="text-3xl font-bold mb-4">承認決裁システム</h1>
        <p className="text-gray-600 mb-8">
          初期化済みのプレースホルダ画面です。今後ログイン・ダッシュボード等を実装します。
        </p>
        <div className="text-sm text-gray-500">
          API health: <code className="font-mono">GET http://localhost:5000/health</code>
        </div>
      </div>
    </main>
  );
}
