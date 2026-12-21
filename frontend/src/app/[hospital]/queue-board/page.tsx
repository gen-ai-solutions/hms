import type { Metadata } from "next";
import { AutoRefresh } from "@/components/hospital/ClinicForms";
import { getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { QueueBoardEntry } from "@/lib/api/types";
import { hospitalOrNotFound } from "@/lib/hospital-page";

const t = getMessages();

export const metadata: Metadata = { title: "Waiting room · HMS", robots: { index: false } };

/**
 * The waiting-room screen, for a television in the waiting area. Public, so it needs no
 * login on that screen, and it shows only token numbers and doctors' names, never patients.
 * `?departmentId=` shows one department.
 */
export default async function QueueBoardPage({ params, searchParams }: PageProps<"/[hospital]/queue-board">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  const department = (await searchParams).departmentId;
  const query = typeof department === "string" && department ? `?departmentId=${encodeURIComponent(department)}` : "";
  const board = await apiFetch<QueueBoardEntry[]>(`/api/v1/h/${slug}/queue-board${query}`);

  return (
    <main className="mx-auto w-full max-w-6xl flex-1 px-6 py-8">
      <AutoRefresh seconds={15} />
      <h1 className="text-3xl font-semibold">{hospital.name} · {t.clinic.boardTitle}</h1>
      <p className="mt-1 text-lg text-zinc-500">{t.clinic.boardHint}</p>
      {board.length === 0 ? (
        <p className="mt-10 text-2xl text-zinc-500">{t.clinic.noBoard}</p>
      ) : (
        <ul className="mt-8 grid gap-6 md:grid-cols-2 xl:grid-cols-3">
          {board.map((e) => (
            <li key={e.doctorId} className="rounded-xl border border-zinc-200 p-6 dark:border-zinc-800" data-testid="board-doctor">
              <p className="text-xl font-semibold">{e.doctorName}</p>
              <p className="text-zinc-500">{e.departmentName}</p>
              <p className="mt-4 text-sm uppercase tracking-wide text-zinc-500">{t.clinic.nowSeeing}</p>
              <p className="text-6xl font-bold tabular-nums" aria-live="polite">{e.nowSeeing ?? "–"}</p>
              <p className="mt-4 text-sm uppercase tracking-wide text-zinc-500">{t.clinic.next}</p>
              <p className="text-2xl font-semibold tabular-nums">{e.next.length > 0 ? e.next.join("  ") : "–"}</p>
              <p className="mt-2 text-sm text-zinc-500">{t.clinic.waiting}: {e.waiting}</p>
            </li>
          ))}
        </ul>
      )}
    </main>
  );
}
