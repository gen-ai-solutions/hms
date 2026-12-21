import Link from "next/link";
import { Suspense } from "react";
import { connection } from "next/server";
import { SystemStatusCard } from "@/components/SystemStatusCard";
import { getMessages } from "@/i18n";
import { getSystemStatus } from "@/lib/system-status";

const messages = getMessages();

export default function Home() {
  return (
    <div className="flex flex-1 flex-col bg-zinc-50 dark:bg-black">
      <header className="border-b border-zinc-200 bg-white px-6 py-4 dark:border-zinc-800 dark:bg-zinc-950">
        <p className="text-xl font-bold tracking-tight">{messages.app.name}</p>
        <p className="text-sm text-zinc-500">{messages.app.tagline}</p>
      </header>

      <main className="mx-auto flex w-full max-w-3xl flex-1 flex-col items-start gap-8 px-6 py-12">
        <div className="max-w-xl">
          <h1 className="text-3xl font-semibold tracking-tight">{messages.app.tagline}</h1>
          <p className="mt-3 text-zinc-600 dark:text-zinc-400">{messages.app.description}</p>
        </div>

        {/* The page shell renders at once; the status streams in when the API answers. */}
        <Suspense fallback={<SystemStatusCard messages={messages.status} />}>
          <LiveSystemStatus />
        </Suspense>
      </main>

      <footer className="flex gap-4 px-6 py-4 text-xs text-zinc-500">
        <span>{messages.footer.stage}</span>
        <Link href="/platform/login" className="hover:underline">
          {messages.platform.loginTitle}
        </Link>
      </footer>
    </div>
  );
}

async function LiveSystemStatus() {
  // Read at request time, never at build time: the API may be down while building.
  await connection();
  const status = await getSystemStatus();
  return <SystemStatusCard status={status} messages={messages.status} />;
}
