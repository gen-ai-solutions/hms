import Link from "next/link";
import { Badge, ButtonLink, EmptyState, PageHeader, Table, Td } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { DepartmentAdmin } from "@/lib/api/types";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();

export default async function DepartmentsPage({ params }: PageProps<"/[hospital]/departments">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Management"] });
  const departments = await apiFetch<DepartmentAdmin[]>(`/api/v1/h/${slug}/admin/departments`, { session: { kind: "hospital", slug } });

  return (
    <>
      <PageHeader title={t.setup.departmentsTitle} description={t.setup.departmentsDescription}
        actions={<ButtonLink href={`/${slug}/departments/new`}>{t.setup.addDepartment}</ButtonLink>} />
      {departments.length === 0 ? (
        <EmptyState>{t.common.noResults}</EmptyState>
      ) : (
        <Table head={[t.setup.departmentName, t.setup.doctors, t.setup.managers, t.staff.status]}>
          {departments.map((d) => (
            <tr key={d.id}>
              <Td>
                <Link href={`/${slug}/departments/${d.id}`} className="font-medium text-sky-700 hover:underline">
                  {d.name}
                </Link>
              </Td>
              <Td>{d.doctorCount}</Td>
              <Td>{d.managers.map((m) => m.fullName).join(", ") || "—"}</Td>
              <Td>{d.isActive ? <Badge tone="good">{t.staff.active}</Badge> : <Badge tone="bad">{t.setup.inactive}</Badge>}</Td>
            </tr>
          ))}
        </Table>
      )}
    </>
  );
}
