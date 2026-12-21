import { notFound } from "next/navigation";
import { PatientDetailsForm } from "@/components/hospital/PatientForms";
import { Alert, ButtonLink, Card, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch, apiFetchOrNull } from "@/lib/api/server";
import type { Allergen, PatientProfile } from "@/lib/api/types";
import { requireHospitalUser } from "@/lib/session";
import { updateMyPatient } from "../../../actions";

const t = getMessages();

export default async function EditRecordPage({ params, searchParams }: PageProps<"/[hospital]/records/[id]">) {
  const { hospital: slug, id } = await params;
  await requireHospitalUser(slug, { roles: ["Patient"] });
  const session = { kind: "hospital", slug } as const;
  const [patient, allergens] = await Promise.all([
    apiFetchOrNull<PatientProfile>(`/api/v1/h/${slug}/me/patients/${id}`, { session }),
    apiFetch<Allergen[]>(`/api/v1/h/${slug}/allergens`),
  ]);
  if (!patient) notFound();
  const added = (await searchParams).added === "1";

  return (
    <>
      <PageHeader
        title={fill(t.records.editTitle, { name: patient.fullName })}
        description={`${t.records.mrn}: ${patient.medicalRecordNumber}`}
        actions={
          <ButtonLink href={`/${slug}/records`} variant="secondary">
            {t.common.back}
          </ButtonLink>
        }
      />
      <div className="flex flex-col gap-4">
        {added && <Alert tone="good">{t.records.added}</Alert>}
        <Card>
          <PatientDetailsForm action={updateMyPatient.bind(null, slug, patient.id)} t={t} patient={patient} allergens={allergens} />
        </Card>
      </div>
    </>
  );
}
