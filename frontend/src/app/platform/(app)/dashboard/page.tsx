import Link from "next/link";
import { Stat } from "@/components/hospital/ReportBits";
import { HospitalStatusBadge } from "@/components/platform/HospitalStatusBadge";
import { Card, EmptyState, PageHeader, Table, Td } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { PlatformHospitalRow, PlatformReport } from "@/lib/api/types";
import { formatDateTime } from "@/lib/format";
import { requirePlatformUser } from "@/lib/session";

const t = getMessages();

/** "12 of 15", or "12 (no limit)"; amber from 80% of the limit. */
function Usage({ used, limit }: { used: number; limit: number | null }) {
  if (limit === null) return <>{fill(t.platformReports.unlimited, { count: used })}</>;
  const near = limit > 0 && used / limit >= 0.8;
  return <span className={near ? "font-semibold text-amber-700 dark:text-amber-400" : undefined}>{fill(t.platformReports.ofLimit, { count: used, limit })}</span>;
}

function HospitalRows({ rows }: { rows: PlatformHospitalRow[] }) {
  return (
    <Table head={[t.platformReports.hospital, t.platformReports.plan, t.platformReports.appointments, t.platformReports.staff, t.platformReports.doctors, t.platformReports.patients, t.platformReports.lastLogin]}>
      {rows.map((h) => (
        <tr key={h.hospitalId} data-testid="platform-hospital">
          <Td>
            <Link href={`/platform/hospitals/${h.hospitalId}`} className="font-medium hover:underline">{h.name}</Link>
            <span className="ms-2"><HospitalStatusBadge status={h.status} /></span>
          </Td>
          <Td>{h.plan}</Td>
          <Td><Usage used={h.appointmentsThisMonth} limit={h.maxMonthlyAppointments} /></Td>
          <Td><Usage used={h.activeStaff} limit={h.maxStaff} /></Td>
          <Td><Usage used={h.activeDoctors} limit={h.maxDoctors} /></Td>
          <Td>{h.patients}</Td>
          <Td className="text-xs">{h.lastLoginAt ? formatDateTime(h.lastLoginAt) : t.platformReports.never}</Td>
        </tr>
      ))}
    </Table>
  );
}

/** The platform owner's view of every hospital's plan usage. Counts only (ADR-0045). */
export default async function PlatformDashboard() {
  await requirePlatformUser();
  const report = await apiFetch<PlatformReport>("/api/v1/platform/reports/overview", { session: { kind: "platform" } });
  return (
    <>
      <PageHeader title={t.platformReports.title} description={t.platformReports.description} />
      <div className="flex flex-col gap-6">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          <Stat label={t.platformReports.hospitals} value={report.hospitals} note={fill(t.platformReports.activeHospitals, { count: report.activeHospitals })} />
          <Stat label={t.platformReports.thisMonth} value={report.appointmentsThisMonth} note={fill(t.platformReports.lastMonth, { count: report.appointmentsLastMonth })} />
          <Stat label={t.platformReports.patients} value={report.patients} />
        </div>
        <Card title={t.platformReports.nearLimits}>
          <p className="-mt-2 mb-4 text-sm text-zinc-500">{t.platformReports.nearLimitsHelp}</p>
          {report.nearLimits.length === 0 ? <EmptyState>{t.platformReports.noneNear}</EmptyState> : <HospitalRows rows={report.nearLimits} />}
        </Card>
        <Card title={t.platformReports.hospitals}>
          <HospitalRows rows={report.byHospital} />
        </Card>
      </div>
    </>
  );
}
