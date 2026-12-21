import Link from "next/link";
import { AppointmentStatusBadge, AppointmentWhen, FeeBadge } from "@/components/hospital/AppointmentBits";
import { CheckInForm, PaymentForm, SweepNoShows, WaiveForm } from "@/components/hospital/ClinicForms";
import { DecisionButton } from "@/components/hospital/SetupForms";
import { Button, ButtonLink, Card, EmptyState, Field, PageHeader, SelectField, Table, Td } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { Appointment, AttentionItem, HospitalProfile, PublicDoctor } from "@/lib/api/types";
import { localToday, requestTime } from "@/lib/format";
import { requireHospitalUser } from "@/lib/session";
import { deskCancel } from "../../booking-actions";
import { checkIn, markNoShow, markRemainingNoShows, takePayment, undoCheckIn, waiveFee } from "../../clinic-actions";

const t = getMessages();

export default async function DeskPage({ params, searchParams }: PageProps<"/[hospital]/desk">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Manager", "Management"] });
  const q = await searchParams;
  const one = (v: string | string[] | undefined) => (typeof v === "string" && v ? v : undefined);
  const date = one(q.date);
  const doctorId = one(q.doctorId);
  const query = new URLSearchParams();
  if (date) query.set("date", date);
  if (doctorId) query.set("doctorId", doctorId);
  const session = { kind: "hospital", slug } as const;
  const [appointments, attention, doctors, hospital] = await Promise.all([
    apiFetch<Appointment[]>(`/api/v1/h/${slug}/desk/appointments?${query}`, { session }),
    apiFetch<AttentionItem[]>(`/api/v1/h/${slug}/desk/attention`, { session }),
    apiFetch<PublicDoctor[]>(`/api/v1/h/${slug}/doctors`),
    apiFetch<HospitalProfile>(`/api/v1/h/${slug}`),
  ]);

  const today = localToday(hospital.timeZoneId);
  const now = requestTime();

  /** What the desk can do with an appointment, by where it stands. */
  const actions = (a: Appointment) => {
    const isToday = a.localDate === today;
    const ended = new Date(a.endsAt).getTime() <= now;
    const open = a.status !== "Cancelled" && a.status !== "NoShow";
    return (
      <div className="flex flex-col gap-2">
        {a.status === "Booked" && isToday && (
          <CheckInForm action={checkIn.bind(null, slug, a.id)} t={t} feeUnpaid={a.feeStatus === "Unpaid"} />
        )}
        {open && a.feeStatus === "Unpaid" && (a.status !== "Booked" || !isToday) && (
          <PaymentForm action={takePayment.bind(null, slug, a.id)} t={t} />
        )}
        {open && a.feeStatus === "Unpaid" && <WaiveForm action={waiveFee.bind(null, slug, a.id)} t={t} />}
        {a.status === "Booked" && (
          <ButtonLink variant="secondary" href={`/${slug}/desk/book?patientId=${a.patient.id}&doctorId=${a.doctor.id}&reschedule=${a.id}`}>
            {t.booking.reschedule}
          </ButtonLink>
        )}
        {a.status === "Booked" && ended && (
          <DecisionButton action={markNoShow.bind(null, slug, a.id)} label={t.clinic.noShow} t={t} confirm={t.clinic.noShowConfirm} />
        )}
        {a.status === "CheckedIn" && a.source !== "WalkIn" && (
          <DecisionButton action={undoCheckIn.bind(null, slug, a.id)} label={t.clinic.undoCheckIn} t={t} confirm={t.clinic.undoConfirm} />
        )}
        {(a.status === "Booked" || a.status === "CheckedIn") && (
          <DecisionButton action={deskCancel.bind(null, slug, a.id)} label={a.status === "CheckedIn" ? t.clinic.leftCancel : t.booking.deskCancel}
            t={t} variant="danger" withNote noteLabel={t.booking.cancelReason} />
        )}
      </div>
    );
  };

  return (
    <>
      <PageHeader title={t.booking.deskTitle} description={t.booking.deskDescription}
        actions={
          <div className="flex flex-wrap gap-2">
            <ButtonLink href={`/${slug}/desk/queues`}>{t.clinic.navQueues}</ButtonLink>
            <ButtonLink href={`/${slug}/desk/follow-ups`} variant="secondary">{t.visits.navFollowUps}</ButtonLink>
            <ButtonLink href={`/${slug}/desk/patients`} variant="secondary">{t.booking.navPatients}</ButtonLink>
          </div>
        } />
      <div className="flex flex-col gap-6">
        {attention.length > 0 && (
          <Card title={t.booking.attention}>
            <p className="mb-3 text-sm text-zinc-500">{t.booking.attentionHint}</p>
            <ul className="flex flex-col divide-y divide-zinc-200 dark:divide-zinc-800">
              {attention.map(({ appointment: a, problem }) => (
                <li key={a.id} className="flex flex-col gap-2 py-3 sm:flex-row sm:justify-between" data-testid="attention">
                  <div className="text-sm">
                    <p className="font-medium"><AppointmentWhen a={a} /> · {a.doctor.fullName}</p>
                    <p>
                      <Link className="text-sky-700 hover:underline" href={`/${slug}/desk/patients/${a.patient.id}`}>{a.patient.fullName}</Link>{" "}
                      <span dir="ltr" className="text-zinc-500">{a.patient.phone}</span>
                    </p>
                    <p className="text-amber-700">{problem}</p>
                  </div>
                  {a.status === "Booked" && (
                    <ButtonLink variant="secondary" href={`/${slug}/desk/book?patientId=${a.patient.id}&doctorId=${a.doctor.id}&reschedule=${a.id}`}>
                      {t.booking.reschedule}
                    </ButtonLink>
                  )}
                </li>
              ))}
            </ul>
          </Card>
        )}
        <form method="get" className="grid gap-3 sm:grid-cols-[auto_1fr_auto] sm:items-end">
          <Field label={t.booking.date} name="date" type="date" defaultValue={date} />
          <SelectField label={t.booking.doctor} name="doctorId" defaultValue={doctorId ?? ""}
            options={[{ value: "", label: t.booking.allDoctors }, ...doctors.map((d) => ({ value: d.id, label: d.fullName }))]} />
          <Button type="submit" variant="secondary">{t.booking.show}</Button>
        </form>
        {(date ?? today) === today && appointments.some((a) => a.status === "Booked" && new Date(a.endsAt).getTime() <= now) && (
          <SweepNoShows action={markRemainingNoShows.bind(null, slug)} t={t} />
        )}
        {appointments.length === 0 ? (
          <EmptyState>{t.booking.noAppointments}</EmptyState>
        ) : (
          <Table head={[t.booking.time, t.booking.patient, t.booking.doctor, t.booking.status, ""]}>
            {appointments.map((a) => (
              <tr key={a.id}>
                <Td className="whitespace-nowrap"><span dir="ltr">{a.localTime}</span></Td>
                <Td>
                  <Link className="font-medium text-sky-700 hover:underline" href={`/${slug}/desk/patients/${a.patient.id}`}>{a.patient.fullName}</Link>
                  <span className="block text-xs text-zinc-500">{a.patient.medicalRecordNumber}</span>
                  {a.reason && <span className="block text-xs text-zinc-500">{a.reason}</span>}
                </Td>
                <Td>{a.doctor.fullName}<span className="block text-xs text-zinc-500">{a.doctor.departmentName}</span></Td>
                <Td>
                  <div className="flex flex-col gap-1">
                    <AppointmentStatusBadge a={a} t={t} />
                    {a.tokenNumber !== null && <span className="text-sm font-semibold">{fill(t.clinic.token, { number: a.tokenNumber })}</span>}
                    {a.status !== "Cancelled" && <FeeBadge a={a} t={t} />}
                    {a.receiptNumber && <span className="text-xs text-zinc-500">{a.receiptNumber}</span>}
                    {a.feeNote && <span className="text-xs text-zinc-500">{a.feeNote}</span>}
                    {a.cancellationReason && <span className="text-xs text-zinc-500">{a.cancellationReason}</span>}
                  </div>
                </Td>
                <Td>{actions(a)}</Td>
              </tr>
            ))}
          </Table>
        )}
      </div>
    </>
  );
}

