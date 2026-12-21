import { notFound } from "next/navigation";
import { PatientBanner, VisitBody } from "@/components/hospital/VisitView";
import { Badge, ButtonLink, Card, EmptyState, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetchOrNull } from "@/lib/api/server";
import type { PatientHistory } from "@/lib/api/types";
import { formatDate, formatDateTime } from "@/lib/format";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();

export default async function PatientHistoryPage({ params }: PageProps<"/[hospital]/clinic/patients/[patientId]">) {
  const { hospital: slug, patientId } = await params;
  await requireHospitalUser(slug, { roles: ["Doctor"] });
  const history = await apiFetchOrNull<PatientHistory>(`/api/v1/h/${slug}/me/doctor/patients/${patientId}/history`, {
    session: { kind: "hospital", slug },
  });
  if (!history) notFound();

  return (
    <>
      <PageHeader title={fill(t.visits.historyTitle, { name: history.patient.fullName })}
        actions={<ButtonLink href={`/${slug}/clinic`} variant="secondary">{t.clinic.navMyDay}</ButtonLink>} />
      <div className="flex flex-col gap-6">
        <PatientBanner patient={history.patient} t={t} />
        {history.visits.length === 0 ? (
          <EmptyState>{t.visits.noVisits}</EmptyState>
        ) : (
          history.visits.map((v) => (
            <Card key={v.id} title={`${formatDate(`${v.date}T12:00:00Z`, "UTC")} · ${v.doctorName} · ${v.departmentName}`}>
              <p className="mb-3">
                <Badge tone={v.status === "Final" ? "good" : "warn"}>{v.status === "Final" ? `${t.visits.signed} ${formatDateTime(v.signedAt)}` : t.visits.draft}</Badge>
              </p>
              <VisitBody t={t} vitals={v.vitals} bmi={v.bodyMassIndex} complaint={v.chiefComplaint} notes={v.clinicalNotes}
                diagnoses={v.diagnoses} prescription={v.prescription} advice={v.adviceToPatient}
                followUpDate={v.followUpDate} followUpNote={v.followUpNote}
                addenda={v.addenda.map((a) => ({ at: formatDateTime(a.at), text: a.text, by: a.byName }))} />
            </Card>
          ))
        )}
      </div>
    </>
  );
}
