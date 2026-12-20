import type { Messages } from "@/i18n";
import type { DependencyHealth, SystemStatus } from "@/lib/system-status";

type Props = {
  /** Omit while the status is still loading. */
  status?: SystemStatus;
  messages: Messages["status"];
};

/**
 * Shows whether the API and database are reachable. Purely presentational,
 * so it is easy to test; the data comes from getSystemStatus().
 */
export function SystemStatusCard({ status, messages }: Props) {
  return (
    <section
      aria-labelledby="system-status-heading"
      className="w-full max-w-md rounded-xl border border-zinc-200 bg-white p-6 shadow-sm dark:border-zinc-800 dark:bg-zinc-900"
    >
      <h2 id="system-status-heading" className="text-lg font-semibold">
        {messages.heading}
      </h2>
      {status === undefined ? (
        <p className="mt-4 text-sm text-zinc-500" role="status">
          {messages.checking}
        </p>
      ) : (
        <dl className="mt-4 grid grid-cols-[auto_1fr] gap-x-6 gap-y-2 text-sm">
          <dt className="text-zinc-500">{messages.api}</dt>
          <dd>
            <Badge ok={status.api === "online"}>
              {status.api === "online" ? messages.online : messages.offline}
            </Badge>
          </dd>
          {status.api === "online" && (
            <>
              <dt className="text-zinc-500">{messages.database}</dt>
              <dd>
                <Badge ok={status.database === "healthy"}>{healthLabel(status.database, messages)}</Badge>
              </dd>
              <dt className="text-zinc-500">{messages.version}</dt>
              {/* Version strings are always left-to-right, even on an Urdu screen. */}
              <dd dir="ltr" className="text-start font-mono text-xs leading-5">
                {status.version}
              </dd>
            </>
          )}
        </dl>
      )}
    </section>
  );
}

function healthLabel(health: DependencyHealth, messages: Messages["status"]): string {
  switch (health) {
    case "healthy":
      return messages.healthy;
    case "unhealthy":
      return messages.unhealthy;
    default:
      return messages.unknown;
  }
}

function Badge({ ok, children }: { ok: boolean; children: React.ReactNode }) {
  return (
    <span
      className={`inline-flex items-center gap-1.5 rounded-full px-2 py-0.5 text-xs font-medium ${
        ok
          ? "bg-emerald-50 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300"
          : "bg-red-50 text-red-700 dark:bg-red-950 dark:text-red-300"
      }`}
    >
      <span aria-hidden className={`size-1.5 rounded-full ${ok ? "bg-emerald-500" : "bg-red-500"}`} />
      {children}
    </span>
  );
}
