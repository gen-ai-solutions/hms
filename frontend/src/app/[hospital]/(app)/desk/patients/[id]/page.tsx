import { notFound } from "next/navigation";
import { AppointmentStatusBadge, AppointmentWhen } from "@/components/hospital/AppointmentBits";
import { ResetPatientPassword } from "@/components/hospital/BookingForms";
import { WalkInForm } from "@/components/hospital/ClinicForms";
import { PatientDetailsForm } from "@/components/hospital/PatientForms";
import { Alert, Button, ButtonLink, Card, EmptyState, PageHeader, SelectField } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch, apiFetchOrNull } from "@/lib/api/server";
import type { Allergen, Appointment, PatientProfile, PublicDoctor } from "@/lib/api/types";
import { requireHospitalUser } from "@/lib/session";
import { deskGiveOnlineAccess, deskResetPatientPassword, deskUpdatePatient } from "../../../../booking-actions";
import { addWalkIn } from "../../../../clinic-actions";

const t = getMessages();

export default async function DeskPatientPage({ params, searchParams }: PageProps<"/[hospital]/desk/patients/[id]">) {
  const { hospital: slug, id } = await params;
  await requireHospitalUser(slug, { roles: ["Manager", "Management"] });
  const session = { kind: "hospital", slug } as const;
  const patient = await apiFetchOrNull<PatientProfile>(`/api/v1/h/${slug}/desk/patients/${id}`, { session });
  if (!patient) notFound();
  const [history, doctors, allergens] = await Promise.all([
    apiFetch<Appointment[]>(`/api/v1/h/${slug}/desk/patients/${id}/appointments`, { session }),
    apiFetch<PublicDoctor[]>(`/api/v1/h/${slug}/doctors`),
    apiFetch<Allergen[]>(`/api/v1/h/${slug}/allergens`),
  ]);
  const booked = (await searchParams).booked === "1";

  return (
    <>
      <PageHeader title={patient.fullName} description={`${t.booking.mrn}: ${patient.medicalRecordNumber} · ${t.records.age}: ${patient.age}`}
        actions={<ButtonLink href={`/${slug}/desk/patients`} variant="secondary">{t.common.back}</ButtonLink>} />
      <div className="flex flex-col gap-6">
        {booked && <Alert tone="good">{t.booking.bookedDesk}</Alert>}
        <Card title={t.booking.bookFor}>
          <form method="get" action={`/${slug}/desk/book`} className="grid gap-3 sm:grid-cols-[1fr_auto] sm:items-end">
            <input type="hidden" name="patientId" value={patient.id} />
            <SelectField label={t.booking.doctor} name="doctorId" options={doctors.map((d) => ({ value: d.id, label: `${d.fullName} · ${d.departmentName}` }))} />
            <Button type="submit">{t.booking.chooseTime}</Button>
          </form>
        </Card>
        {doctors.length > 0 && (
          <Card title={t.clinic.walkInTitle}>
            <p className="mb-3 text-sm text-zinc-500">{t.clinic.walkInHint}</p>
            <WalkInForm action={addWalkIn.bind(null, slug, patient.id)} t={t} doctors={doctors} />
          </Card>
        )}
        <Card title={t.booking.history}>
          {history.length === 0 ? <EmptyState>{t.booking.noPast}</EmptyState> : (
            <ul className="flex flex-col gap-2 text-sm">
              {history.map((a) => (
                <li key={a.id} className="flex flex-wrap items-center gap-2">
                  <AppointmentWhen a={a} /> · {a.doctor.fullName} <AppointmentStatusBadge a={a} t={t} />
                </li>
              ))}
            </ul>
          )}
        </Card>
        <Card>
          <PatientDetailsForm action={deskUpdatePatient.bind(null, slug, patient.id)} t={t} patient={patient} allergens={allergens} />
        </Card>
        {patient.isAccountHolder && (
          <Card>
            <ResetPatientPassword action={deskResetPatientPassword.bind(null, slug, patient.id)} t={t} />
          </Card>
        )}
        {!patient.hasLogin && (
          <Card title={t.booking.onlineAccess}>
            <p className="mb-3 text-sm text-zinc-500">{t.booking.onlineAccessHint}</p>
            <ResetPatientPassword action={deskGiveOnlineAccess.bind(null, slug, patient.id)} t={t}
              label={t.booking.onlineAccess} confirm={t.booking.onlineAccessConfirm} />
          </Card>
        )}
      </div>
    </>
  );
}
