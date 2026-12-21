import { DecisionButton } from "@/components/hospital/SetupForms";
import { Badge, Button, ButtonLink, EmptyState, PageHeader, SelectField, Table, Td } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { NotificationStatus, OutboxMessage, Paged } from "@/lib/api/types";
import { formatDateTime } from "@/lib/format";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { requireHospitalUser } from "@/lib/session";
import { retryMessage } from "../../message-actions";

const t = getMessages();
const statuses: NotificationStatus[] = ["Pending", "Sent", "Failed", "Cancelled", "Skipped"];
const tone = { Pending: "info", Sent: "good", Failed: "bad", Cancelled: "neutral", Skipped: "neutral" } as const;

/** Management's outbox: what was sent to patients, what is waiting, and what failed. */
export default async function MessagesPage({ params, searchParams }: PageProps<"/[hospital]/messages">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  await requireHospitalUser(slug, { roles: ["Management"] });
  const q = await searchParams;
  const status = typeof q.status === "string" && statuses.includes(q.status as NotificationStatus) ? q.status : undefined;
  const page = Math.max(1, Number(typeof q.page === "string" ? q.page : 1) || 1);
  const query = new URLSearchParams({ page: String(page), pageSize: "50" });
  if (status) query.set("status", status);
  const result = await apiFetch<Paged<OutboxMessage>>(`/api/v1/h/${slug}/admin/messages?${query}`, { session: { kind: "hospital", slug } });
  const link = (p: number) => `/${slug}/messages?${new URLSearchParams({ ...(status ? { status } : {}), page: String(p) })}`;

  return (
    <>
      <PageHeader title={t.messages.title} description={t.messages.description} />
      <form method="get" className="mb-4 flex flex-wrap items-end gap-3">
        <SelectField label={t.messages.status} name="status" defaultValue={status ?? ""}
          options={[{ value: "", label: t.messages.all }, ...statuses.map((s) => ({ value: s, label: t.messages[`status_${s}`] }))]} />
        <Button type="submit" variant="secondary">{t.booking.show}</Button>
      </form>
      {result.items.length === 0 ? (
        <EmptyState>{t.messages.none}</EmptyState>
      ) : (
        <Table head={[t.messages.when, t.messages.to, t.messages.message, t.messages.status]}>
          {result.items.map((m) => (
            <tr key={m.id} data-testid="outbox-row">
              <Td className="whitespace-nowrap text-xs">{formatDateTime(m.sentAt ?? m.sendAfter, hospital.timeZoneId)}</Td>
              <Td className="text-xs">
                {t.messages[`channel_${m.channel}`]}
                <span className="block" dir="ltr">{m.recipient}</span>
              </Td>
              <Td>
                <p className="text-xs text-zinc-500">{t.messages[`kind_${m.kind}`]}</p>
                <p className="font-medium">{m.subject}</p>
                <p className="text-xs text-zinc-500">{m.body}</p>
              </Td>
              <Td>
                <div className="flex flex-col items-start gap-1">
                  <Badge tone={tone[m.status]}>{t.messages[`status_${m.status}`]}</Badge>
                  {m.attempts > 1 && <span className="text-xs text-zinc-500">{fill(t.messages.attempts, { count: m.attempts })}</span>}
                  {m.lastError && <span className="text-xs text-zinc-500">{m.lastError}</span>}
                  {m.status === "Failed" && m.kind !== "PasswordResetCode" && (
                    <DecisionButton action={retryMessage.bind(null, slug, m.id)} label={t.messages.retry} t={t} />
                  )}
                </div>
              </Td>
            </tr>
          ))}
        </Table>
      )}
      <div className="mt-4 flex gap-2">
        {page > 1 && <ButtonLink variant="secondary" href={link(page - 1)}>{t.messages.newer}</ButtonLink>}
        {page * result.pageSize < result.totalCount && <ButtonLink variant="secondary" href={link(page + 1)}>{t.messages.older}</ButtonLink>}
      </div>
    </>
  );
}
