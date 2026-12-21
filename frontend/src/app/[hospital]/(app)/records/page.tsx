import Link from "next/link";
import { Badge, ButtonLink, Card, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { PatientProfile } from "@/lib/api/types";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();

export default async function MyRecordsPage({ params }: PageProps<"/[hospital]/records">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Patient"] });
  const patients = await apiFetch<PatientProfile[]>(`/api/v1/h/${slug}/me/patients`, { session: { kind: "hospital", slug } });

  return (
    <>
      <PageHeader
        title={t.records.title}
        description={t.records.description}
        actions={patients.length < 10 && <ButtonLink href={`/${slug}/records/new`}>{t.records.addMember}</ButtonLink>}
      />
      <div className="grid gap-4 sm:grid-cols-2">
        {patients.map((p) => (
          <Card key={p.id}>
            <div className="flex items-start justify-between gap-2">
              <div>
                <h2 className="font-semibold">{p.fullName}</h2>
                <p className="text-sm text-zinc-500">
                  {t.records.mrn}: {p.medicalRecordNumber} · {t.records.age}: {p.age}
                </p>
              </div>
              {p.isAccountHolder && <Badge tone="info">{t.records.you}</Badge>}
            </div>
            <p className="mt-3 text-sm">
              {t.records.allergies}:{" "}
              {p.noKnownAllergies
                ? t.records.noKnownAllergies
                : p.allergies.length === 0
                  ? "—"
                  : p.allergies.map((a) => (a.code === "other" ? a.description : a.name)).join(", ")}
            </p>
            <Link href={`/${slug}/records/${p.id}`} className="mt-3 inline-block text-sm font-medium text-sky-700 hover:underline">
              {t.records.edit}
            </Link>
          </Card>
        ))}
      </div>
    </>
  );
}
