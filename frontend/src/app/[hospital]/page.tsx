import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { ButtonLink, Card, EmptyState } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { DepartmentSummary, PublicDoctor } from "@/lib/api/types";
import { formatMoney, formatPhone } from "@/lib/format";
import { lookupHospital } from "@/lib/hospital";

const t = getMessages();

export async function generateMetadata({ params }: PageProps<"/[hospital]">): Promise<Metadata> {
  const lookup = await lookupHospital((await params).hospital);
  return { title: lookup.state === "ok" ? `${lookup.hospital.name} · HMS` : "HMS" };
}

/** A hospital's public page: who they are, how to reach them, and their departments. */
export default async function HospitalHome({ params }: PageProps<"/[hospital]">) {
  const { hospital: slug } = await params;
  const lookup = await lookupHospital(slug);

  if (lookup.state === "not_found") notFound();
  if (lookup.state === "paused") {
    return (
      <main className="mx-auto w-full max-w-xl flex-1 px-6 py-16">
        <h1 className="text-2xl font-semibold">{t.hospitalPublic.pausedTitle}</h1>
        <p className="mt-2 text-zinc-600">{t.hospitalPublic.pausedBody}</p>
      </main>
    );
  }

  const { hospital } = lookup;
  const [departments, doctors] = await Promise.all([
    apiFetch<DepartmentSummary[]>(`/api/v1/h/${hospital.slug}/departments`),
    apiFetch<PublicDoctor[]>(`/api/v1/h/${hospital.slug}/doctors`),
  ]);

  return (
    <main className="mx-auto w-full max-w-3xl flex-1 px-6 py-12">
      <h1 className="text-3xl font-semibold tracking-tight">{hospital.name}</h1>
      {hospital.city && <p className="mt-1 text-zinc-600">{hospital.city}</p>}
      <div className="mt-6 flex flex-wrap gap-3">
        <ButtonLink href={`/${hospital.slug}/login`}>{t.hospitalPublic.staffLogin}</ButtonLink>
        <ButtonLink href={`/${hospital.slug}/register`} variant="secondary">
          {t.hospitalPublic.signUp}
        </ButtonLink>
      </div>

      <div className="mt-8 grid gap-6 sm:grid-cols-2">
        <Card title={t.hospitalPublic.departments}>
          {departments.length === 0 ? (
            <EmptyState>{t.hospitalPublic.noDepartments}</EmptyState>
          ) : (
            <ul className="flex flex-col gap-2 text-sm">
              {departments.map((d) => (
                <li key={d.id}>
                  <span className="font-medium">{d.name}</span>
                  {d.description && <span className="block text-zinc-500">{d.description}</span>}
                </li>
              ))}
            </ul>
          )}
        </Card>
        <Card title={t.hospitalPublic.doctors} className="sm:col-span-2">
          {doctors.length === 0 ? (
            <EmptyState>{t.hospitalPublic.noDoctors}</EmptyState>
          ) : (
            <ul className="grid gap-3 text-sm sm:grid-cols-2">
              {doctors.map((d) => (
                <li key={d.id}>
                  <span className="font-medium">{d.fullName}</span>
                  <span className="block text-zinc-500">
                    {d.specialty} · {d.departmentName} · {formatMoney(d.consultationFee)}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </Card>
        <Card title={t.hospitalPublic.contact}>
          <ul className="flex flex-col gap-1 text-sm">
            {hospital.contactPhone && <li dir="ltr" className="text-start">{formatPhone(hospital.contactPhone)}</li>}
            {hospital.contactEmail && <li>{hospital.contactEmail}</li>}
            {hospital.address && <li>{hospital.address}</li>}
          </ul>
        </Card>
      </div>
    </main>
  );
}
