import { AutoRefresh } from "@/components/hospital/ClinicForms";
import { NowSeeing, QueueLine } from "@/components/hospital/QueueBits";
import { ButtonLink, Card, EmptyState, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { DoctorDay } from "@/lib/api/types";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();

export default async function QueuesPage({ params }: PageProps<"/[hospital]/desk/queues">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Manager", "Management"] });
  const days = await apiFetch<DoctorDay[]>(`/api/v1/h/${slug}/desk/queues`, { session: { kind: "hospital", slug } });

  return (
    <>
      <AutoRefresh seconds={30} />
      <PageHeader title={t.clinic.queuesTitle} description={t.clinic.queuesDescription}
        actions={
          <div className="flex flex-wrap gap-2">
            <ButtonLink href={`/${slug}/desk`} variant="secondary">{t.booking.navDesk}</ButtonLink>
            <ButtonLink href={`/${slug}/queue-board`} variant="secondary">{t.clinic.boardOpen}</ButtonLink>
          </div>
        } />
      {days.length === 0 ? (
        <EmptyState>{t.clinic.noQueues}</EmptyState>
      ) : (
        <div className="grid gap-4 lg:grid-cols-2">
          {days.map((day) => (
            <Card key={day.doctor.id} title={`${day.doctor.fullName} · ${day.doctor.departmentName}`}>
              <div className="flex flex-col gap-3">
                <NowSeeing day={day} t={t} />
                <div>
                  <h3 className="text-sm font-semibold">
                    {t.clinic.waiting} ({day.waiting.length})
                  </h3>
                  {day.waiting.length === 0 ? (
                    <p className="text-sm text-zinc-500">{t.clinic.emptyQueue}</p>
                  ) : (
                    <ul className="divide-y divide-zinc-200 dark:divide-zinc-800">
                      {day.waiting.map((a) => <QueueLine key={a.id} a={a} t={t} />)}
                    </ul>
                  )}
                </div>
                <p className="text-xs text-zinc-500">
                  {t.clinic.notArrived}: {day.notArrived.length} · {t.clinic.finished}: {day.finished.length}
                  {day.averageWaitMinutes > 0 && ` · ${fill(t.clinic.averageWait, { minutes: day.averageWaitMinutes })}`}
                </p>
              </div>
            </Card>
          ))}
        </div>
      )}
    </>
  );
}
