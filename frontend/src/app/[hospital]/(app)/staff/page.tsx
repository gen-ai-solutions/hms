import Link from "next/link";
import { Badge, Button, ButtonLink, EmptyState, PageHeader, SelectField, Table, Td } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { Paged, StaffSummary } from "@/lib/api/types";
import { formatDateTime, formatPhone } from "@/lib/format";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();

export default async function StaffListPage({ params, searchParams }: PageProps<"/[hospital]/staff">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  await requireHospitalUser(slug, { roles: ["Management"] });
  const q = await searchParams;
  const one = (v: string | string[] | undefined) => (typeof v === "string" && v !== "" ? v : undefined);
  const query = new URLSearchParams();
  for (const key of ["role", "active", "search", "page"]) {
    const value = one(q[key]);
    if (value) query.set(key, value);
  }
  const result = await apiFetch<Paged<StaffSummary>>(`/api/v1/h/${slug}/staff?${query}`, { session: { kind: "hospital", slug } });

  const pageLink = (page: number) => {
    const next = new URLSearchParams(query);
    next.set("page", String(page));
    return `/${slug}/staff?${next}`;
  };

  return (
    <>
      <PageHeader title={t.staff.title} description={t.staff.description} actions={<ButtonLink href={`/${slug}/staff/new`}>{t.staff.add}</ButtonLink>} />
      <form className="mb-4 grid gap-3 sm:grid-cols-[1fr_auto_auto_auto] sm:items-end" method="get">
        <div className="flex flex-col gap-1">
          <label htmlFor="search" className="text-sm font-medium">
            {t.common.search}
          </label>
          <input
            id="search"
            name="search"
            defaultValue={one(q.search)}
            className="rounded-lg border border-zinc-300 px-3 py-2 text-sm dark:border-zinc-700 dark:bg-zinc-950"
          />
        </div>
        <SelectField
          label={t.staff.role}
          name="role"
          defaultValue={one(q.role) ?? ""}
          options={[{ value: "", label: t.staff.allRoles }, ...(["Doctor", "Manager", "Management"] as const).map((r) => ({ value: r, label: t.roles[r] }))]}
        />
        <SelectField
          label={t.staff.status}
          name="active"
          defaultValue={one(q.active) ?? ""}
          options={[
            { value: "", label: t.staff.allStatuses },
            { value: "true", label: t.staff.active },
            { value: "false", label: t.staff.disabled },
          ]}
        />
        <Button type="submit" variant="secondary">
          {t.common.search}
        </Button>
      </form>

      {result.items.length === 0 ? (
        <EmptyState>{t.common.noResults}</EmptyState>
      ) : (
        <Table head={[t.staff.name, t.staff.phone, t.staff.role, t.staff.status, t.staff.lastLogin]}>
          {result.items.map((s) => (
            <tr key={s.id}>
              <Td>
                <Link href={`/${slug}/staff/${s.id}`} className="font-medium text-sky-700 hover:underline">
                  {s.fullName}
                </Link>
              </Td>
              <Td>
                <span dir="ltr">{formatPhone(s.phone)}</span>
              </Td>
              <Td>{t.roles[s.role]}</Td>
              <Td>
                <div className="flex flex-wrap gap-1">
                  <Badge tone={s.isActive ? "good" : "bad"}>{s.isActive ? t.staff.active : t.staff.disabled}</Badge>
                  {s.mustChangePassword && <Badge tone="warn">{t.staff.mustChange}</Badge>}
                  {s.twoStepEnabled && <Badge tone="info">{t.twoStep.staffColumn}</Badge>}
                </div>
              </Td>
              <Td>{s.lastLoginAt ? formatDateTime(s.lastLoginAt, hospital.timeZoneId) : t.staff.never}</Td>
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
