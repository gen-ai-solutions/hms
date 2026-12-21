import Link from "next/link";
import { Button, Card, EmptyState, PageHeader, SelectField } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { DepartmentSummary, PublicDoctor } from "@/lib/api/types";
import { formatMoney } from "@/lib/format";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();

export default async function BookPage({ params, searchParams }: PageProps<"/[hospital]/book">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Patient"] });
  const q = await searchParams;
  const one = (v: string | string[] | undefined) => (typeof v === "string" && v ? v : undefined);
  const query = new URLSearchParams();
  if (one(q.departmentId)) query.set("departmentId", one(q.departmentId)!);
  if (one(q.search)) query.set("search", one(q.search)!);
  const [departments, doctors] = await Promise.all([
    apiFetch<DepartmentSummary[]>(`/api/v1/h/${slug}/departments`),
    apiFetch<PublicDoctor[]>(`/api/v1/h/${slug}/doctors?${query}`),
  ]);

  return (
    <>
      <PageHeader title={t.booking.bookTitle} description={t.booking.bookDescription} />
      <form method="get" className="mb-4 grid gap-3 sm:grid-cols-[1fr_1fr_auto] sm:items-end">
        <SelectField label={t.setup.department} name="departmentId" defaultValue={one(q.departmentId) ?? ""}
          options={[{ value: "", label: t.booking.allDepartments }, ...departments.map((d) => ({ value: d.id, label: d.name }))]} />
        <div className="flex flex-col gap-1">
          <label htmlFor="search" className="text-sm font-medium">{t.booking.searchDoctors}</label>
          <input id="search" name="search" defaultValue={one(q.search)} className="rounded-lg border border-zinc-300 px-3 py-2 text-sm dark:border-zinc-700 dark:bg-zinc-950" />
        </div>
        <Button type="submit" variant="secondary">{t.common.search}</Button>
      </form>
      {doctors.length === 0 ? (
        <EmptyState>{t.booking.noDoctors}</EmptyState>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2">
          {doctors.map((d) => (
            <Card key={d.id}>
              <h2 className="font-semibold">{d.fullName}</h2>
              <p className="text-sm text-zinc-500">{d.specialty} · {d.departmentName}</p>
              {d.qualifications && <p className="text-sm text-zinc-500">{d.qualifications}</p>}
              <p className="mt-2 text-sm">{t.booking.fee}: {formatMoney(d.consultationFee)}</p>
              <Link href={`/${slug}/book/${d.id}`} className="mt-3 inline-block text-sm font-medium text-sky-700 hover:underline">
                {t.booking.chooseDoctor}
              </Link>
            </Card>
          ))}
        </div>
      )}
    </>
  );
}
