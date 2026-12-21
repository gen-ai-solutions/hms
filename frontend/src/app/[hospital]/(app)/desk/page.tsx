import Link from "next/link";
import { AppointmentStatusBadge, AppointmentWhen, FeeBadge } from "@/components/hospital/AppointmentBits";
import { DecisionButton } from "@/components/hospital/SetupForms";
import { Button, ButtonLink, Card, EmptyState, Field, PageHeader, SelectField, Table, Td } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { Appointment, AttentionItem, PublicDoctor } from "@/lib/api/types";
import { requireHospitalUser } from "@/lib/session";
import { deskCancel } from "../../booking-actions";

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
  const [appointments, attention, doctors] = await Promise.all([
    apiFetch<Appointment[]>(`/api/v1/h/${slug}/desk/appointments?${query}`, { session }),
    apiFetch<AttentionItem[]>(`/api/v1/h/${slug}/desk/attention`, { session }),
    apiFetch<PublicDoctor[]>(`/api/v1/h/${slug}/doctors`),
  ]);

  const actions = (a: Appointment) =>
    a.status === "Booked" ? (
      <div className="flex flex-col gap-2">
        <ButtonLink variant="secondary" href={`/${slug}/desk/book?patientId=${a.patient.id}&doctorId=${a.doctor.id}&reschedule=${a.id}`}>
          {t.booking.reschedule}
        </ButtonLink>
        <DecisionButton action={deskCancel.bind(null, slug, a.id)} label={t.booking.deskCancel} t={t} variant="danger" withNote noteLabel={t.booking.cancelReason} />
      </div>
    ) : null;

  return (
    <>
      <PageHeader title={t.booking.deskTitle} description={t.booking.deskDescription}
        actions={<ButtonLink href={`/${slug}/desk/patients`}>{t.booking.navPatients}</ButtonLink>} />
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
                  {actions(a)}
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
                    {a.status !== "Cancelled" && <FeeBadge a={a} t={t} />}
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

