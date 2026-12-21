import Link from "next/link";
import { Badge, Button, EmptyState, Field, PageHeader, SelectField, Table, Td } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { AuditEntry, Paged } from "@/lib/api/types";
import { describeAuditDetails as describe } from "@/lib/audit";
import { formatDateTime, startOfDay, startOfNextDay } from "@/lib/format";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();

const actions = [
  "Create", "Update", "Delete", "View", "Login", "LoginFailed", "Logout", "PasswordChanged",
  "PasswordReset", "AccountDisabled", "AccountEnabled", "RoleChanged", "Export",
];

export default async function AuditPage({ params, searchParams }: PageProps<"/[hospital]/audit">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  await requireHospitalUser(slug, { roles: ["Management"] });
  const q = await searchParams;
  const one = (v: string | string[] | undefined) => (typeof v === "string" && v !== "" ? v : undefined);
  const query = new URLSearchParams({ pageSize: "50" });
  const from = one(q.from);
  const to = one(q.to);
  // Dates from the form are days in the hospital's zone; the API takes instants.
  if (from) query.set("from", startOfDay(from, hospital.timeZoneId));
  if (to) query.set("to", startOfNextDay(to, hospital.timeZoneId));
  for (const key of ["action", "entityType", "entityId", "userId", "page"]) {
    const value = one(q[key]);
    if (value) query.set(key, value);
  }
  const result = await apiFetch<Paged<AuditEntry>>(`/api/v1/h/${slug}/audit?${query}`, { session: { kind: "hospital", slug } });
  const pageLink = (page: number) => {
    const next = new URLSearchParams(Object.entries(q).filter((e): e is [string, string] => typeof e[1] === "string"));
    next.set("page", String(page));
    return `/${slug}/audit?${next}`;
  };

  return (
    <>
      <PageHeader title={t.audit.title} description={t.audit.description} />
      <form method="get" className="mb-4 grid gap-3 sm:grid-cols-[auto_auto_auto_auto] sm:items-end">
        <Field label={t.audit.from} name="from" type="date" defaultValue={from} />
        <Field label={t.audit.to} name="to" type="date" defaultValue={to} />
        <SelectField
          label={t.audit.action}
          name="action"
          defaultValue={one(q.action) ?? ""}
          options={[{ value: "", label: t.audit.anyAction }, ...actions.map((a) => ({ value: a, label: a }))]}
        />
        <Button type="submit" variant="secondary">
          {t.audit.filter}
        </Button>
      </form>
      {result.items.length === 0 ? (
        <EmptyState>{t.common.noResults}</EmptyState>
      ) : (
        <Table head={[t.audit.when, t.audit.who, t.audit.action, t.audit.what, t.audit.details]}>
          {result.items.map((e) => (
            <tr key={e.id}>
              <Td className="whitespace-nowrap">{formatDateTime(e.occurredAt, hospital.timeZoneId)}</Td>
              <Td>
                {e.userName ?? t.audit.system}
                {e.userRole && <span className="block text-xs text-zinc-500">{e.userRole}</span>}
              </Td>
              <Td>
                <Badge tone={e.action === "LoginFailed" ? "bad" : e.action === "View" ? "neutral" : "info"}>{e.action}</Badge>
              </Td>
              <Td>
                <Link className="hover:underline" href={`/${slug}/audit?entityType=${e.entityType}&entityId=${e.entityId ?? ""}`}>
                  {e.entityType}
                </Link>
                {e.ipAddress && <span className="block text-xs text-zinc-500" dir="ltr">{e.ipAddress}</span>}
              </Td>
              <Td className="text-xs">
                {describe(e.details).map((line) => (
                  <span key={line} className="block">
                    {line}
                  </span>
                ))}
              </Td>
            </tr>
          ))}
        </Table>
      )}
      {result.totalPages > 1 && (
        <nav className="mt-4 flex items-center gap-3 text-sm">
          {result.page > 1 && <Link href={pageLink(result.page - 1)}>{t.common.previous}</Link>}
          <span>{fill(t.common.pageOf, { page: result.page, total: result.totalPages })}</span>
          {result.page < result.totalPages && <Link href={pageLink(result.page + 1)}>{t.common.next}</Link>}
        </nav>
      )}
    </>
  );
}
