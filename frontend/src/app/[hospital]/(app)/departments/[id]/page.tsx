import { notFound } from "next/navigation";
import { DecisionButton, DepartmentForm, ManagersForm } from "@/components/hospital/SetupForms";
import { Alert, ButtonLink, Card, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch, apiFetchOrNull } from "@/lib/api/server";
import type { DepartmentAdmin, Paged, StaffSummary } from "@/lib/api/types";
import { requireHospitalUser } from "@/lib/session";
import { setDepartmentActive, setDepartmentManagers, updateDepartment } from "../../../setup-actions";

const t = getMessages();

export default async function DepartmentPage({ params }: PageProps<"/[hospital]/departments/[id]">) {
  const { hospital: slug, id } = await params;
  await requireHospitalUser(slug, { roles: ["Management"] });
  const session = { kind: "hospital", slug } as const;
  const department = await apiFetchOrNull<DepartmentAdmin>(`/api/v1/h/${slug}/admin/departments/${id}`, { session });
  if (!department) notFound();
  const managers = await apiFetch<Paged<StaffSummary>>(`/api/v1/h/${slug}/staff?role=Manager&active=true&pageSize=100`, { session });

  return (
    <>
      <PageHeader title={department.name} actions={<ButtonLink href={`/${slug}/departments`} variant="secondary">{t.common.back}</ButtonLink>} />
      <div className="flex flex-col gap-6">
        {!department.isActive && <Alert tone="warn">{t.setup.inactive}</Alert>}
        <Card>
          <DepartmentForm action={updateDepartment.bind(null, slug, id)} t={t} department={department} />
        </Card>
        <Card title={t.setup.managers}>
          <ManagersForm action={setDepartmentManagers.bind(null, slug, id)} t={t}
            managers={managers.items.map((m) => ({ id: m.id, fullName: m.fullName }))} chosen={department.managers} />
        </Card>
        <Card>
          {department.isActive ? (
            <DecisionButton action={setDepartmentActive.bind(null, slug, id, false)} label={t.setup.deactivate} t={t} variant="danger" confirm={t.setup.deactivateConfirm} />
          ) : (
            <DecisionButton action={setDepartmentActive.bind(null, slug, id, true)} label={t.setup.activate} t={t} />
          )}
        </Card>
      </div>
    </>
  );
}
