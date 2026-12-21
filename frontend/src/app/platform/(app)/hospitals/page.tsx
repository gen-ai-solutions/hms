import Link from "next/link";
import { HospitalStatusBadge } from "@/components/platform/HospitalStatusBadge";
import { Button, ButtonLink, EmptyState, PageHeader, Table, Td } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { HospitalSummary, Paged } from "@/lib/api/types";
import { formatDate } from "@/lib/format";
import { requirePlatformUser } from "@/lib/session";

const t = getMessages();

export default async function HospitalsPage({ searchParams }: PageProps<"/platform/hospitals">) {
  await requirePlatformUser();
  const params = await searchParams;
  const search = typeof params.search === "string" ? params.search : "";
  const status = typeof params.status === "string" ? params.status : "";
  const page = Number(params.page) || 1;

  const query = new URLSearchParams({ page: String(page), pageSize: "25" });
  if (search) query.set("search", search);
  if (status) query.set("status", status);
  const result = await apiFetch<Paged<HospitalSummary>>(`/api/v1/platform/hospitals?${query}`, { session: { kind: "platform" } });

  const pageLink = (p: number) => {
    const q = new URLSearchParams(query);
    q.set("page", String(p));
    return `/platform/hospitals?${q}`;
  };

  return (
    <>
      <PageHeader
        title={t.platform.hospitals}
        description={t.platform.hospitalsDescription}
        actions={<ButtonLink href="/platform/hospitals/new">{t.platform.newHospital}</ButtonLink>}
      />

      <form className="mb-4 flex flex-wrap items-end gap-2" role="search">
        <input
          name="search"
          defaultValue={search}
          placeholder={t.common.search}
          aria-label={t.common.search}
          className="w-64 rounded-lg border border-zinc-300 px-3 py-2 text-sm dark:border-zinc-700 dark:bg-zinc-950"
        />
        <select
          name="status"
          defaultValue={status}
          aria-label={t.platform.status}
          className="rounded-lg border border-zinc-300 px-3 py-2 text-sm dark:border-zinc-700 dark:bg-zinc-950"
        >
          <option value="">{t.common.all}</option>
          <option value="Active">{t.platform.statusActive}</option>
          <option value="Paused">{t.platform.statusPaused}</option>
          <option value="Removed">{t.platform.statusRemoved}</option>
        </select>
        <Button variant="secondary" type="submit">
          {t.common.search}
        </Button>
      </form>

      {result.items.length === 0 ? (
        <EmptyState>{t.common.noResults}</EmptyState>
      ) : (
        <Table head={[t.platform.name, t.platform.slug, t.platform.status, t.platform.plan, t.platform.city, t.platform.created]}>
          {result.items.map((h) => (
            <tr key={h.id}>
              <Td>
                <Link href={`/platform/hospitals/${h.id}`} className="font-medium text-sky-700 hover:underline">
                  {h.name}
                </Link>
              </Td>
              <Td className="font-mono text-xs">{h.slug}</Td>
              <Td>
                <HospitalStatusBadge status={h.status} />
              </Td>
              <Td>{h.plan}</Td>
              <Td>{h.city ?? "—"}</Td>
              <Td>{formatDate(h.createdAt)}</Td>
            </tr>
          ))}
        </Table>
      )}

      {result.totalPages > 1 && (
        <nav className="mt-4 flex items-center gap-3 text-sm" aria-label="Pages">
          {page > 1 && <Link href={pageLink(page - 1)}>{t.common.previous}</Link>}
          <span>{fill(t.common.pageOf, { page, total: result.totalPages })}</span>
          {page < result.totalPages && <Link href={pageLink(page + 1)}>{t.common.next}</Link>}
        </nav>
      )}
    </>
  );
}
