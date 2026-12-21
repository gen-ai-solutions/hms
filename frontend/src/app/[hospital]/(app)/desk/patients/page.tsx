import Link from "next/link";
import { DeskRegisterForm } from "@/components/hospital/BookingForms";
import { Button, Card, EmptyState, Field, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { PatientRef } from "@/lib/api/types";
import { requireHospitalUser } from "@/lib/session";
import { deskRegisterPatient } from "../../../booking-actions";

const t = getMessages();

export default async function DeskPatientsPage({ params, searchParams }: PageProps<"/[hospital]/desk/patients">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Manager", "Management"] });
  const search = (await searchParams).search;
  const term = typeof search === "string" ? search.trim() : "";
  const results = term.length >= 3
    ? await apiFetch<PatientRef[]>(`/api/v1/h/${slug}/desk/patients?search=${encodeURIComponent(term)}`, { session: { kind: "hospital", slug } })
    : null;

  return (
    <>
      <PageHeader title={t.booking.patientsTitle} description={t.booking.patientsDescription} />
      <div className="flex flex-col gap-6">
        <Card>
          <form method="get" className="grid gap-3 sm:grid-cols-[1fr_auto] sm:items-end">
            <Field label={t.booking.searchPatients} name="search" defaultValue={term} minLength={3} />
            <Button type="submit" variant="secondary">{t.common.search}</Button>
          </form>
          {results && (results.length === 0 ? (
            <div className="mt-4"><EmptyState>{t.booking.noPatients}</EmptyState></div>
          ) : (
            <ul className="mt-4 flex flex-col gap-2 text-sm">
              {results.map((p) => (
                <li key={p.id}>
                  <Link className="font-medium text-sky-700 hover:underline" href={`/${slug}/desk/patients/${p.id}`}>{p.fullName}</Link>{" "}
                  <span className="text-zinc-500">{p.medicalRecordNumber} · <span dir="ltr">{p.phone}</span></span>
                </li>
              ))}
            </ul>
          ))}
        </Card>
        <Card title={t.booking.registerTitle}>
          <p className="mb-4 text-sm text-zinc-500">{t.booking.registerHint}</p>
          <DeskRegisterForm action={deskRegisterPatient.bind(null, slug)} t={t} />
        </Card>
      </div>
    </>
  );
}
