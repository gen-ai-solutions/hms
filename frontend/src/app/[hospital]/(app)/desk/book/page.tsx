import { notFound } from "next/navigation";
import { DeskBookForm, RescheduleForm } from "@/components/hospital/BookingForms";
import { Card, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch, apiFetchOrNull } from "@/lib/api/server";
import { ApiError } from "@/lib/api/problem";
import type { DoctorSlots, PatientProfile } from "@/lib/api/types";
import { formatMoney } from "@/lib/format";
import { requireHospitalUser } from "@/lib/session";
import { deskBook, deskReschedule } from "../../../booking-actions";

const t = getMessages();

export default async function DeskBookPage({ searchParams, params }: PageProps<"/[hospital]/desk/book">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Manager", "Management"] });
  const q = await searchParams;
  const patientId = typeof q.patientId === "string" ? q.patientId : "";
  const doctorId = typeof q.doctorId === "string" ? q.doctorId : "";
  const reschedule = typeof q.reschedule === "string" ? q.reschedule : undefined;
  const from = typeof q.from === "string" ? `&from=${q.from}` : "";
  const session = { kind: "hospital", slug } as const;
  const patient = await apiFetchOrNull<PatientProfile>(`/api/v1/h/${slug}/desk/patients/${patientId}`, { session });
  if (!patient) notFound();
  let slots: DoctorSlots;
  try {
    slots = await apiFetch<DoctorSlots>(`/api/v1/h/${slug}/desk/doctors/${doctorId}/slots?days=7${from}`, { session });
  } catch (error) {
    if (error instanceof ApiError && (error.status === 404 || error.status === 422 || error.status === 400)) notFound();
    throw error;
  }

  return (
    <>
      <PageHeader title={fill(t.booking.deskBookTitle, { name: patient.fullName })}
        description={`${slots.doctorName} · ${fill(t.booking.slotsDescription, { minutes: slots.slotMinutes, fee: formatMoney(slots.fee) })}`} />
      <Card>
        {reschedule ? (
          <RescheduleForm action={deskReschedule.bind(null, slug, reschedule)} slots={slots} t={t} />
        ) : (
          <DeskBookForm action={deskBook.bind(null, slug, patient.id, doctorId)} slots={slots} t={t} />
        )}
      </Card>
    </>
  );
}
