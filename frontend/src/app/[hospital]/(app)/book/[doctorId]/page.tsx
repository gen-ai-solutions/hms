import Link from "next/link";
import { notFound } from "next/navigation";
import { BookForm, RescheduleForm } from "@/components/hospital/BookingForms";
import { Alert, Card, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import { ApiError } from "@/lib/api/problem";
import type { Appointment, DoctorSlots, PatientProfile } from "@/lib/api/types";
import { formatMoney } from "@/lib/format";
import { requireHospitalUser } from "@/lib/session";
import { bookAppointment, rescheduleMyAppointment } from "../../../booking-actions";

const t = getMessages();

function addDays(date: string, days: number) {
  const d = new Date(`${date}T12:00:00Z`);
  d.setUTCDate(d.getUTCDate() + days);
  return d.toISOString().slice(0, 10);
}

export default async function DoctorSlotsPage({ params, searchParams }: PageProps<"/[hospital]/book/[doctorId]">) {
  const { hospital: slug, doctorId } = await params;
  await requireHospitalUser(slug, { roles: ["Patient"] });
  const q = await searchParams;
  const from = typeof q.from === "string" ? q.from : undefined;
  const rescheduleId = typeof q.reschedule === "string" ? q.reschedule : undefined;
  const session = { kind: "hospital", slug } as const;

  let slots: DoctorSlots;
  try {
    slots = await apiFetch<DoctorSlots>(`/api/v1/h/${slug}/doctors/${doctorId}/slots?days=7${from ? `&from=${from}` : ""}`);
  } catch (error) {
    if (error instanceof ApiError && (error.status === 404 || error.code === "doctor_not_bookable")) notFound();
    throw error;
  }
  const patients = await apiFetch<PatientProfile[]>(`/api/v1/h/${slug}/me/patients`, { session });
  const moving = rescheduleId
    ? (await apiFetch<Appointment[]>(`/api/v1/h/${slug}/me/appointments`, { session })).find((a) => a.id === rescheduleId)
    : undefined;
  const firstDay = slots.days[0]?.date;
  const lastDay = slots.days.at(-1)?.date;
  const keep = rescheduleId ? `&reschedule=${rescheduleId}` : "";

  return (
    <>
      <PageHeader
        title={moving ? fill(t.booking.rescheduleTitle, { doctor: slots.doctorName }) : fill(t.booking.slotsTitle, { doctor: slots.doctorName })}
        description={fill(t.booking.slotsDescription, { minutes: slots.slotMinutes, fee: formatMoney(slots.fee) })}
      />
      <Card>
        <div className="mb-4 flex justify-between text-sm">
          {firstDay && <Link className="text-sky-700 hover:underline" href={`/${slug}/book/${doctorId}?from=${addDays(firstDay, -7)}${keep}`}>{t.booking.earlier}</Link>}
          {lastDay && <Link className="text-sky-700 hover:underline" href={`/${slug}/book/${doctorId}?from=${addDays(lastDay, 1)}${keep}`}>{t.booking.later}</Link>}
        </div>
        {rescheduleId && !moving ? (
          <Alert tone="bad">{t.common.noResults}</Alert>
        ) : moving ? (
          <RescheduleForm action={rescheduleMyAppointment.bind(null, slug, moving.id)} slots={slots} t={t} />
        ) : (
          <BookForm action={bookAppointment.bind(null, slug, doctorId)} slots={slots} patients={patients} t={t} />
        )}
      </Card>
    </>
  );
}
