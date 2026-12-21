import Link from "next/link";
import { Badge, ButtonLink, EmptyState, PageHeader, Table, Td } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { FollowUp } from "@/lib/api/types";
import { formatDate } from "@/lib/format";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();
const day = (d: string) => formatDate(`${d}T12:00:00Z`, "UTC");

/** Follow-ups the doctors asked for: who, with whom, by when, and whether booked. No clinical content. */
export default async function FollowUpsPage({ params }: PageProps<"/[hospital]/desk/follow-ups">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Manager", "Management"] });
  const items = await apiFetch<FollowUp[]>(`/api/v1/h/${slug}/desk/follow-ups`, { session: { kind: "hospital", slug } });

  return (
    <>
      <PageHeader title={t.visits.followUpsTitle} description={t.visits.followUpsDescription}
        actions={<ButtonLink href={`/${slug}/desk`} variant="secondary">{t.booking.navDesk}</ButtonLink>} />
      {items.length === 0 ? (
        <EmptyState>{t.visits.noFollowUps}</EmptyState>
      ) : (
        <Table head={[t.visits.due, t.booking.patient, t.booking.doctor, t.booking.status]}>
          {items.map((f) => (
            <tr key={f.visitId} data-testid="follow-up">
              <Td className="whitespace-nowrap">{day(f.dueDate)}</Td>
              <Td>
                <Link className="font-medium text-sky-700 hover:underline" href={`/${slug}/desk/patients/${f.patient.id}`}>{f.patient.fullName}</Link>
                <span className="block text-xs text-zinc-500" dir="ltr">{f.patient.phone}</span>
              </Td>
              <Td>{f.doctor.fullName}<span className="block text-xs text-zinc-500">{f.doctor.departmentName}</span></Td>
              <Td>
                {f.bookedFor ? (
                  <Badge tone="good">{fill(t.visits.booked, { date: day(f.bookedFor) })}</Badge>
                ) : (
                  <div className="flex flex-col items-start gap-2">
                    <Badge tone="warn">{t.visits.notBooked}</Badge>
                    <ButtonLink variant="secondary" href={`/${slug}/desk/book?patientId=${f.patient.id}&doctorId=${f.doctor.id}`}>{t.visits.bookFollowUp}</ButtonLink>
                  </div>
                )}
              </Td>
            </tr>
          ))}
        </Table>
      )}
    </>
  );
}
