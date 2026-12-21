import Link from "next/link";
import { Card, EmptyState, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { PatientVisit } from "@/lib/api/types";
import { formatDate } from "@/lib/format";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();

export default async function MyVisitsPage({ params }: PageProps<"/[hospital]/visits">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Patient"] });
  const visits = await apiFetch<PatientVisit[]>(`/api/v1/h/${slug}/me/visits`, { session: { kind: "hospital", slug } });

  return (
    <>
      <PageHeader title={t.visits.myVisitsTitle} description={t.visits.myVisitsDescription} />
      {visits.length === 0 ? (
        <EmptyState>{t.visits.noVisits}</EmptyState>
      ) : (
        <Card>
          <ul className="divide-y divide-zinc-200 dark:divide-zinc-800">
            {visits.map((v) => (
              <li key={v.id} className="py-3 text-sm" data-testid="my-visit">
                <Link href={`/${slug}/visits/${v.id}`} className="font-medium text-sky-700 hover:underline">
                  {formatDate(`${v.date}T12:00:00Z`, "UTC")} · {v.doctorName}
                </Link>
                <p className="text-zinc-500">{v.patientName} · {v.departmentName}</p>
                {v.diagnoses.length > 0 && <p>{v.diagnoses.map((d) => d.description).join(", ")}</p>}
              </li>
            ))}
          </ul>
        </Card>
      )}
    </>
  );
}
