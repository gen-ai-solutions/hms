import Link from "next/link";
import { Badge, ButtonLink, EmptyState, PageHeader, Table, Td } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { DoctorAdmin } from "@/lib/api/types";
import { formatMoney } from "@/lib/format";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();

export default async function DoctorsPage({ params }: PageProps<"/[hospital]/doctors">) {
  const { hospital: slug } = await params;
  const user = await requireHospitalUser(slug, { roles: ["Management", "Manager"] });
  const doctors = await apiFetch<DoctorAdmin[]>(`/api/v1/h/${slug}/admin/doctors`, { session: { kind: "hospital", slug } });

  return (
    <>
      <PageHeader title={t.setup.doctorsTitle} description={t.setup.doctorsDescription}
        actions={user.role === "Management" && <ButtonLink href={`/${slug}/doctors/new`}>{t.setup.addDoctor}</ButtonLink>} />
      {doctors.length === 0 ? (
        <EmptyState>{t.common.noResults}</EmptyState>
      ) : (
        <Table head={[t.staff.name, t.setup.department, t.setup.specialty, t.setup.feeShort, t.staff.status]}>
          {doctors.map((d) => (
            <tr key={d.id}>
              <Td>
                <Link href={`/${slug}/doctors/${d.id}`} className="font-medium text-sky-700 hover:underline">
                  {d.fullName}
                </Link>
              </Td>
              <Td>{d.departmentName}</Td>
              <Td>{d.specialty}</Td>
              <Td>{formatMoney(d.consultationFee)}</Td>
              <Td>
                {!d.accountActive ? (
                  <Badge tone="bad">{t.staff.disabled}</Badge>
                ) : d.isAcceptingBookings ? (
                  <Badge tone="good">{t.setup.accepting}</Badge>
                ) : (
                  <Badge tone="warn">{t.setup.notAccepting}</Badge>
                )}
              </Td>
            </tr>
          ))}
        </Table>
      )}
    </>
  );
}
