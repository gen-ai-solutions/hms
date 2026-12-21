import { Bar, Stat } from "@/components/hospital/ReportBits";
import { Alert, Button, ButtonLink, Card, EmptyState, Field, PageHeader, SelectField, Table, Td } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import { ApiError } from "@/lib/api/problem";
import type { DepartmentAdmin, HospitalReport, TodayReport } from "@/lib/api/types";
import { formatDate, formatMoney, formatPercent } from "@/lib/format";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();
const day = /^\d{4}-\d{2}-\d{2}$/;
const guid = /^[0-9a-f-]{36}$/i;

const minutes = (m: number | null) => (m === null ? t.reports.none : fill(t.reports.minutes, { count: m }));

/**
 * Reports for management (whole hospital) and managers (their departments). Built from
 * appointments only, so nothing clinical is shown, by design (ADR-0044).
 */
export default async function ReportsPage({ params, searchParams }: PageProps<"/[hospital]/reports">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  const user = await requireHospitalUser(slug, { roles: ["Management", "Manager"] });
  const session = { kind: "hospital", slug } as const;
  const q = await searchParams;
  const pick = (key: string, pattern: RegExp) => (typeof q[key] === "string" && pattern.test(q[key]) ? q[key] : undefined);
  const filters = { from: pick("from", day), to: pick("to", day), departmentId: pick("departmentId", guid) };
  const query = new URLSearchParams(Object.entries(filters).filter((e): e is [string, string] => Boolean(e[1])));

  let report: HospitalReport | null = null;
  let error: string | null = null;
  try {
    report = await apiFetch<HospitalReport>(`/api/v1/h/${slug}/reports/overview?${query}`, { session });
  } catch (e) {
    if (!(e instanceof ApiError) || (e.status !== 400 && e.status !== 403)) throw e;
    error = Object.values(e.problem.errors ?? {}).flat()[0] ?? e.problem.detail ?? e.problem.title;
  }
  const [today, departments] = await Promise.all([
    apiFetch<TodayReport>(`/api/v1/h/${slug}/reports/today`, { session }),
    user.role === "Management" ? apiFetch<DepartmentAdmin[]>(`/api/v1/h/${slug}/admin/departments`, { session }) : Promise.resolve(null),
  ]);
  // Managers pick from the departments their report covers; the API decides which those are.
  const departmentOptions = departments
    ? departments.map((d) => ({ value: d.id, label: d.name }))
    : (report?.byDepartment ?? []).map((d) => ({ value: d.departmentId, label: d.department }));
  const busiestDay = Math.max(0, ...(report?.byDay ?? []).map((d) => d.counts.total));
  const busiestAhead = Math.max(0, ...today.weekAhead.map((d) => d.counts.total));

  return (
    <>
      <PageHeader
        title={t.reports.title}
        description={user.role === "Manager" ? `${t.reports.description} ${t.reports.managerScope}` : t.reports.description}
        actions={report && <ButtonLink variant="secondary" href={`/${slug}/reports/export?${query}`}>{t.reports.download}</ButtonLink>}
      />

      <div className="flex flex-col gap-6">
        <Card title={t.reports.todayTitle}>
          <p className="-mt-2 mb-4 text-sm text-zinc-500">{t.reports.todayDescription}</p>
          <div className="mb-4 grid grid-cols-2 gap-3 md:grid-cols-4">
            <Stat label={t.reports.waitingNow} value={today.waiting} />
            <Stat label={t.reports.seen} value={today.seen} />
            <Stat label={t.reports.stillToArrive} value={today.stillToArrive} />
            <Stat label={t.reports.noShows} value={today.noShows} />
          </div>
          {today.doctors.length === 0 ? (
            <EmptyState>{t.reports.noData}</EmptyState>
          ) : (
            <Table head={[t.reports.doctor, t.reports.booked, t.reports.waitingNow, t.reports.seen, t.reports.noShows, t.reports.averageWait, t.reports.longestWait]}>
              {today.doctors.map((d) => (
                <tr key={d.doctorId} data-testid="today-doctor">
                  <Td>
                    <span className="font-medium">{d.doctor}</span>
                    <span className="block text-xs text-zinc-500">{d.department}</span>
                  </Td>
                  <Td>{d.booked}</Td>
                  <Td>{d.waiting + d.inConsultation}</Td>
                  <Td>{d.seen}</Td>
                  <Td>{d.noShows}</Td>
                  <Td>{minutes(d.averageWaitMinutes)}</Td>
                  <Td className={d.longestWaitingMinutes !== null && d.longestWaitingMinutes >= 60 ? "font-semibold text-amber-700 dark:text-amber-400" : undefined}>
                    {minutes(d.longestWaitingMinutes)}
                  </Td>
                </tr>
              ))}
            </Table>
          )}
          <h3 className="mb-2 mt-6 text-sm font-semibold">{t.reports.weekAhead}</h3>
          <ul className="grid gap-1 text-sm">
            {today.weekAhead.map((d) => (
              <li key={d.date} className="grid grid-cols-[8rem_1fr_3rem] items-center gap-3">
                <span>{formatDate(`${d.date}T12:00:00Z`, hospital.timeZoneId)}</span>
                <Bar value={d.counts.total - d.counts.cancelled} max={busiestAhead} />
                <span className="text-end tabular-nums">{d.counts.total - d.counts.cancelled}</span>
              </li>
            ))}
          </ul>
        </Card>

        <form method="get" className="flex flex-wrap items-end gap-3" aria-label={t.reports.title}>
          <Field label={t.reports.from} name="from" type="date" defaultValue={report?.from ?? filters.from} />
          <Field label={t.reports.to} name="to" type="date" defaultValue={report?.to ?? filters.to} />
          <SelectField label={t.reports.department} name="departmentId" defaultValue={filters.departmentId ?? ""}
            options={[{ value: "", label: t.reports.allDepartments }, ...departmentOptions]} />
          <Button type="submit" variant="secondary">{t.reports.show}</Button>
          <p className="basis-full text-xs text-zinc-500">{t.reports.rangeHelp}</p>
        </form>

        {error && <Alert tone="bad">{error}</Alert>}
        {report && (
          <>
            <div className="grid grid-cols-2 gap-3 md:grid-cols-5">
              <Stat label={t.reports.appointments} value={report.totals.total}
                note={fill(t.reports.bySource, { online: report.totals.online, desk: report.totals.desk, walkIns: report.totals.walkIns })} />
              <Stat label={t.reports.seen} value={report.totals.completed} />
              <Stat label={t.reports.noShowRate} value={formatPercent(report.totals.noShowRate)}
                tone={(report.totals.noShowRate ?? 0) >= 0.15 ? "warn" : undefined}
                note={`${report.totals.noShows} ${t.reports.noShows.toLowerCase()}`} />
              <Stat label={t.reports.patients} value={report.uniquePatients} note={fill(t.reports.newPatients, { count: report.newPatients })} />
              <Stat label={t.reports.averageWait} value={minutes(report.averageWaitMinutes)} />
            </div>

            <Card title={t.reports.collected}>
              <p className="text-2xl font-semibold tabular-nums">{formatMoney(report.fees.collected)}</p>
              <p className="mt-1 text-sm text-zinc-500">
                {fill(t.reports.waived, { count: report.fees.waivedCount, amount: formatMoney(report.fees.waivedAmount) })}
                {" · "}
                {fill(t.reports.unpaid, { count: report.fees.unpaidCount, amount: formatMoney(report.fees.unpaidAmount) })}
              </p>
              {report.fees.byMethod.length > 0 && (
                <div className="mt-4">
                  <Table head={[t.reports.method, t.reports.count, t.reports.amount]}>
                    {report.fees.byMethod.map((m) => (
                      <tr key={m.method}>
                        <Td>{t.clinic[`method_${m.method}`]}</Td>
                        <Td>{m.count}</Td>
                        <Td>{formatMoney(m.amount)}</Td>
                      </tr>
                    ))}
                  </Table>
                </div>
              )}
            </Card>

            {report.totals.total === 0 ? (
              <EmptyState>{t.reports.noData}</EmptyState>
            ) : (
              <>
                <Card title={t.reports.byDoctor}>
                  <Table head={[t.reports.doctor, t.reports.total, t.reports.completed, t.reports.noShows, t.reports.cancelled, t.reports.averageWait, t.reports.consultation]}>
                    {report.byDoctor.map((d) => (
                      <tr key={d.doctorId} data-testid="report-doctor">
                        <Td>
                          <span className="font-medium">{d.doctor}</span>
                          <span className="block text-xs text-zinc-500">{d.department}</span>
                        </Td>
                        <Td>{d.counts.total}</Td>
                        <Td>{d.counts.completed}</Td>
                        <Td>{d.counts.noShows} <span className="text-xs text-zinc-500">({formatPercent(d.counts.noShowRate)})</span></Td>
                        <Td>{d.counts.cancelled}</Td>
                        <Td>{minutes(d.averageWaitMinutes)}</Td>
                        <Td>{minutes(d.averageConsultationMinutes)}</Td>
                      </tr>
                    ))}
                  </Table>
                </Card>

                <Card title={t.reports.byDepartment}>
                  <Table head={[t.reports.department, t.reports.total, t.reports.completed, t.reports.noShowRate, t.reports.walkIns]}>
                    {report.byDepartment.map((d) => (
                      <tr key={d.departmentId}>
                        <Td>{d.department}</Td>
                        <Td>{d.counts.total}</Td>
                        <Td>{d.counts.completed}</Td>
                        <Td>{formatPercent(d.counts.noShowRate)}</Td>
                        <Td>{d.counts.walkIns}</Td>
                      </tr>
                    ))}
                  </Table>
                </Card>

                <Card title={t.reports.byDay}>
                  <ul className="grid gap-1 text-sm">
                    {report.byDay.map((d) => (
                      <li key={d.date} className="grid grid-cols-[8rem_1fr_6rem] items-center gap-3">
                        <span>{formatDate(`${d.date}T12:00:00Z`, hospital.timeZoneId)}</span>
                        <Bar value={d.counts.total} max={busiestDay} />
                        <span className="text-end tabular-nums">
                          {d.counts.total}
                          {d.counts.noShows > 0 && <span className="text-xs text-amber-700 dark:text-amber-400"> ({d.counts.noShows})</span>}
                        </span>
                      </li>
                    ))}
                  </ul>
                </Card>
              </>
            )}
          </>
        )}
      </div>
    </>
  );
}
