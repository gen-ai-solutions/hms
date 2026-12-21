import { notFound } from "next/navigation";
import { PrintButton } from "@/components/hospital/PrintButton";
import { VisitBody } from "@/components/hospital/VisitView";
import { ButtonLink, Card, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetchOrNull } from "@/lib/api/server";
import type { PatientVisit } from "@/lib/api/types";
import { formatDate } from "@/lib/format";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();

/** A visit summary the patient can print and take to a pharmacy. */
export default async function MyVisitPage({ params }: PageProps<"/[hospital]/visits/[visitId]">) {
  const { hospital: slug, visitId } = await params;
  const hospital = await hospitalOrNotFound(slug);
  await requireHospitalUser(slug, { roles: ["Patient"] });
  const v = await apiFetchOrNull<PatientVisit>(`/api/v1/h/${slug}/me/visits/${visitId}`, { session: { kind: "hospital", slug } });
  if (!v) notFound();

  return (
    <>
      <PageHeader title={fill(t.visits.summaryTitle, { date: formatDate(`${v.date}T12:00:00Z`, "UTC") })}
        description={`${hospital.name} · ${v.doctorName} · ${v.departmentName} · ${v.patientName}`}
        actions={
          <div className="flex flex-wrap gap-2 print:hidden">
            <PrintButton label={t.visits.print} />
            <ButtonLink href={`/${slug}/visits`} variant="secondary">{t.common.back}</ButtonLink>
          </div>
        } />
      <Card>
        <VisitBody t={t} vitals={v.vitals} complaint={v.chiefComplaint} diagnoses={v.diagnoses} prescription={v.prescription}
          advice={v.adviceToPatient} followUpDate={v.followUpDate} followUpNote={v.followUpNote}
          addenda={v.addenda.map((text) => ({ at: "", text }))} />
      </Card>
      {v.followUpDate && (
        <div className="mt-4 print:hidden">
          <ButtonLink href={`/${slug}/book`}>{t.visits.bookFollowUp}</ButtonLink>
        </div>
      )}
    </>
  );
}
