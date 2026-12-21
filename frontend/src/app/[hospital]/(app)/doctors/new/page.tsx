import { NewDoctorForm } from "@/components/hospital/SetupForms";
import { ButtonLink, Card, EmptyState, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { DepartmentAdmin, PersonRef } from "@/lib/api/types";
import { requireHospitalUser } from "@/lib/session";
import { createDoctor } from "../../../setup-actions";

const t = getMessages();

export default async function NewDoctorPage({ params }: PageProps<"/[hospital]/doctors/new">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Management"] });
  const session = { kind: "hospital", slug } as const;
  const [departments, accounts] = await Promise.all([
    apiFetch<DepartmentAdmin[]>(`/api/v1/h/${slug}/admin/departments`, { session }),
    apiFetch<PersonRef[]>(`/api/v1/h/${slug}/admin/doctors/unassigned-accounts`, { session }),
  ]);
  const active = departments.filter((d) => d.isActive);

  return (
    <>
      <PageHeader title={t.setup.newDoctorTitle} actions={<ButtonLink href={`/${slug}/doctors`} variant="secondary">{t.common.back}</ButtonLink>} />
      <Card>
        {active.length === 0 ? (
          <EmptyState>
            <a href={`/${slug}/departments/new`} className="text-sky-700 hover:underline">{t.setup.addDepartment}</a>
          </EmptyState>
        ) : (
          <NewDoctorForm action={createDoctor.bind(null, slug)} t={t} departments={active} accounts={accounts} />
        )}
      </Card>
    </>
  );
}
