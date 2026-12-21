import { notFound } from "next/navigation";
import { AddendumForm } from "@/components/hospital/AddendumForm";
import { VisitEditor } from "@/components/hospital/VisitEditor";
import { PatientBanner, VisitBody } from "@/components/hospital/VisitView";
import { Alert, Badge, ButtonLink, Card, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetchOrNull } from "@/lib/api/server";
import type { VisitWorkspace } from "@/lib/api/types";
import { formatDateTime } from "@/lib/format";
import { requireHospitalUser } from "@/lib/session";
import { addAddendum, saveVisit } from "../../../../visit-actions";

const t = getMessages();

export default async function VisitPage({ params }: PageProps<"/[hospital]/clinic/visits/[appointmentId]">) {
  const { hospital: slug, appointmentId } = await params;
  await requireHospitalUser(slug, { roles: ["Doctor"] });
  const workspace = await apiFetchOrNull<VisitWorkspace>(`/api/v1/h/${slug}/me/doctor/appointments/${appointmentId}/visit`, {
    session: { kind: "hospital", slug },
  });
  if (!workspace) notFound();
  const { appointment, patient, visit, canWrite } = workspace;

  return (
    <>
      <PageHeader title={fill(t.visits.title, { name: patient.fullName })}
        description={`${appointment.localDate} · ${appointment.localTime}${appointment.tokenNumber ? ` · ${fill(t.clinic.token, { number: appointment.tokenNumber })}` : ""}`}
        actions={
          <div className="flex flex-wrap gap-2">
            <ButtonLink href={`/${slug}/clinic/patients/${patient.id}`} variant="secondary">{t.visits.history}</ButtonLink>
            <ButtonLink href={`/${slug}/clinic`} variant="secondary">{t.clinic.navMyDay}</ButtonLink>
          </div>
        } />
      <div className="flex flex-col gap-6">
        <PatientBanner patient={patient} t={t} />
        {appointment.reason && <p className="text-sm"><span className="font-semibold">{t.booking.reason}:</span> {appointment.reason}</p>}
        {visit?.status === "Final" ? (
          <>
            <Card title={`${t.visits.signed} · ${formatDateTime(visit.signedAt)}`}>
              <VisitBody t={t} vitals={visit.vitals} bmi={visit.bodyMassIndex} complaint={visit.chiefComplaint} notes={visit.clinicalNotes}
                diagnoses={visit.diagnoses} prescription={visit.prescription} advice={visit.adviceToPatient}
                followUpDate={visit.followUpDate} followUpNote={visit.followUpNote}
                addenda={visit.addenda.map((a) => ({ at: formatDateTime(a.at), text: a.text, by: a.byName }))} />
            </Card>
            <Card>
              <AddendumForm action={addAddendum.bind(null, slug, appointmentId)} t={t} />
            </Card>
          </>
        ) : canWrite ? (
          <Card title={visit ? `${t.visits.draft}` : undefined}>
            {visit && <p className="mb-3"><Badge tone="warn">{t.visits.draft}</Badge></p>}
            <VisitEditor action={saveVisit.bind(null, slug, appointmentId)} initial={visit} t={t} />
          </Card>
        ) : (
          <Alert tone="warn">{t.visits.notOpen}</Alert>
        )}
      </div>
    </>
  );
}
