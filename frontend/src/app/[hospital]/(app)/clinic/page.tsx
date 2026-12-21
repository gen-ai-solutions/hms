import { AppointmentStatusBadge } from "@/components/hospital/AppointmentBits";
import { AutoRefresh } from "@/components/hospital/ClinicForms";
import { NowSeeing, QueueLine } from "@/components/hospital/QueueBits";
import { DecisionButton } from "@/components/hospital/SetupForms";
import Link from "next/link";
import { Alert, ButtonLink, Card, EmptyState, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { ApiError } from "@/lib/api/problem";
import { apiFetch } from "@/lib/api/server";
import type { DoctorDay, UnsignedItem } from "@/lib/api/types";
import { requireHospitalUser } from "@/lib/session";
import { callNext, finishConsultation, startConsultation } from "../../clinic-actions";

const t = getMessages();

export default async function MyDayPage({ params }: PageProps<"/[hospital]/clinic">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Doctor"] });
  let day: DoctorDay;
  let unsigned: UnsignedItem[];
  try {
    const session = { kind: "hospital", slug } as const;
    [day, unsigned] = await Promise.all([
      apiFetch<DoctorDay>(`/api/v1/h/${slug}/me/doctor/day`, { session }),
      apiFetch<UnsignedItem[]>(`/api/v1/h/${slug}/me/doctor/unsigned`, { session }),
    ]);
  } catch (error) {
    if (error instanceof ApiError && error.code === "no_doctor_profile") {
      return (
        <>
          <PageHeader title={t.clinic.myDayTitle} />
          <Alert tone="warn">{t.setup.noProfile}</Alert>
        </>
      );
    }
    throw error;
  }

  const seeing = day.nowSeeing;
  return (
    <>
      <AutoRefresh seconds={20} />
      <PageHeader title={t.clinic.myDayTitle} description={t.clinic.myDayDescription} />
      <div className="flex flex-col gap-6">
        <NowSeeing day={day} t={t}
          action={
            seeing ? (
              <div className="flex flex-wrap items-end gap-2">
                <ButtonLink href={`/${slug}/clinic/visits/${seeing.id}`}>{t.visits.open}</ButtonLink>
                <DecisionButton action={finishConsultation.bind(null, slug, seeing.id)} label={t.clinic.finish} t={t} variant="secondary" />
              </div>
            ) : day.waiting.length > 0 ? (
              <DecisionButton action={callNext.bind(null, slug)} label={t.clinic.callNext} t={t} variant="primary" />
            ) : null
          } />
        <Card title={`${t.clinic.waiting} (${day.waiting.length})`}>
          {day.waiting.length === 0 ? (
            <EmptyState>{t.clinic.emptyQueue}</EmptyState>
          ) : (
            <ul className="divide-y divide-zinc-200 dark:divide-zinc-800">
              {day.waiting.map((a, i) => (
                <QueueLine key={a.id} a={a} t={t}
                  action={!seeing && i > 0 ? <DecisionButton action={startConsultation.bind(null, slug, a.id)} label={t.clinic.callNow} t={t} /> : undefined} />
              ))}
            </ul>
          )}
        </Card>
        {unsigned.length > 0 && (
          <Card title={`${t.visits.toSign} (${unsigned.length})`}>
            <p className="mb-2 text-sm text-zinc-500">{t.visits.toSignHint}</p>
            <ul className="flex flex-col gap-1 text-sm" data-testid="to-sign">
              {unsigned.map((u) => (
                <li key={u.appointmentId}>
                  <Link className="text-sky-700 hover:underline" href={`/${slug}/clinic/visits/${u.appointmentId}`}>{u.patientName}</Link>{" "}
                  <span className="text-zinc-500">· {u.date} <span dir="ltr">{u.localTime}</span> · {u.hasDraft ? t.visits.draft : t.visits.notWritten}</span>
                </li>
              ))}
            </ul>
          </Card>
        )}
        <div className="grid gap-6 md:grid-cols-2">
          <Card title={`${t.clinic.notArrived} (${day.notArrived.length})`}>
            <ul className="flex flex-col gap-1 text-sm">
              {day.notArrived.map((a) => (
                <li key={a.id}><span dir="ltr">{a.localTime}</span> · {a.patient.fullName}</li>
              ))}
            </ul>
          </Card>
          <Card title={`${t.clinic.finished} (${day.finished.length})`}>
            <ul className="flex flex-col gap-1 text-sm">
              {day.finished.map((a) => (
                <li key={a.id} className="flex items-center gap-2">
                  {a.tokenNumber !== null && <span className="font-semibold">{a.tokenNumber}</span>}{" "}
                  {a.status === "Completed" ? (
                    <Link className="text-sky-700 hover:underline" href={`/${slug}/clinic/visits/${a.id}`}>{a.patient.fullName}</Link>
                  ) : a.patient.fullName}{" "}
                  <AppointmentStatusBadge a={a} t={t} />
                </li>
              ))}
            </ul>
            {day.averageWaitMinutes > 0 && <p className="mt-2 text-xs text-zinc-500">{fill(t.clinic.averageWait, { minutes: day.averageWaitMinutes })}</p>}
          </Card>
        </div>
      </div>
    </>
  );
}
