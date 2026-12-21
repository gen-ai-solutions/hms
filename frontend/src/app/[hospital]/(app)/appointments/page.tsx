import Link from "next/link";
import { AppointmentStatusBadge, AppointmentWhen, FeeBadge } from "@/components/hospital/AppointmentBits";
import { DecisionButton } from "@/components/hospital/SetupForms";
import { Alert, ButtonLink, Card, EmptyState, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { Appointment, HospitalSettings } from "@/lib/api/types";
import { requireHospitalUser } from "@/lib/session";
import { cancelMyAppointment } from "../../booking-actions";

const t = getMessages();

export default async function MyAppointmentsPage({ params, searchParams }: PageProps<"/[hospital]/appointments">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Patient"] });
  const q = await searchParams;
  const session = { kind: "hospital", slug } as const;
  const [upcoming, past, rules] = await Promise.all([
    apiFetch<Appointment[]>(`/api/v1/h/${slug}/me/appointments`, { session }),
    apiFetch<Appointment[]>(`/api/v1/h/${slug}/me/appointments?scope=past`, { session }),
    apiFetch<HospitalSettings>(`/api/v1/h/${slug}/booking-rules`),
  ]);
  const cutoff = rules.cancellationCutoffMinutes;

  const row = (a: Appointment, canAct: boolean) => (
    <li key={a.id} className="flex flex-col gap-2 py-3 sm:flex-row sm:items-start sm:justify-between" data-testid="appointment">
      <div className="text-sm">
        <p className="font-medium"><AppointmentWhen a={a} /></p>
        <p>{a.doctor.fullName} · {a.doctor.departmentName}</p>
        <p className="text-zinc-500">{a.patient.fullName}</p>
        <div className="mt-1 flex flex-wrap gap-1">
          <AppointmentStatusBadge a={a} t={t} />
          {a.status !== "Cancelled" && <FeeBadge a={a} t={t} />}
        </div>
        {a.status === "CheckedIn" && a.tokenNumber !== null && (
          <p className="mt-2 font-semibold" data-testid="my-token">
            {fill(t.clinic.token, { number: a.tokenNumber })} ·{" "}
            {a.peopleAhead ? fill(t.clinic.peopleAhead, { count: a.peopleAhead }) : t.clinic.yourTurnNext}
          </p>
        )}
        {a.status === "InConsultation" && <p className="mt-2 font-semibold">{t.clinic.withDoctor}</p>}
      </div>
      {canAct && (a.patientCanChange ? (
        <div className="flex flex-wrap gap-2">
          <ButtonLink variant="secondary" href={`/${slug}/book/${a.doctor.id}?reschedule=${a.id}`}>{t.booking.reschedule}</ButtonLink>
          <DecisionButton action={cancelMyAppointment.bind(null, slug, a.id)} label={t.booking.cancel} t={t} variant="danger" confirm={t.booking.cancelConfirm} />
        </div>
      ) : (
        <p className="text-xs text-zinc-500">{fill(t.booking.tooLate, { minutes: cutoff })}</p>
      ))}
    </li>
  );

  return (
    <>
      <PageHeader title={t.booking.appointmentsTitle} actions={<ButtonLink href={`/${slug}/book`}>{t.booking.navBook}</ButtonLink>} />
      <div className="flex flex-col gap-6">
        {q.booked === "1" && <Alert tone="good">{t.booking.booked}</Alert>}
        {q.moved === "1" && <Alert tone="good">{t.booking.moved}</Alert>}
        <Card title={t.booking.upcoming}>
          {upcoming.length === 0 ? <EmptyState>{t.booking.noUpcoming} <Link className="text-sky-700" href={`/${slug}/book`}>{t.booking.navBook}</Link></EmptyState>
            : <ul className="divide-y divide-zinc-200 dark:divide-zinc-800">{upcoming.map((a) => row(a, a.status === "Booked"))}</ul>}
        </Card>
        <Card title={t.booking.past}>
          {past.length === 0 ? <EmptyState>{t.booking.noPast}</EmptyState>
            : <ul className="divide-y divide-zinc-200 dark:divide-zinc-800">{past.map((a) => row(a, false))}</ul>}
        </Card>
      </div>
    </>
  );
}
