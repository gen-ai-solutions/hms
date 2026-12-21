import { TimeOffList } from "@/components/hospital/TimeOffList";
import { Card, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { TimeOff } from "@/lib/api/types";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { requireHospitalUser } from "@/lib/session";
import { decideTimeOff } from "../../setup-actions";

const t = getMessages();

export default async function TimeOffPage({ params }: PageProps<"/[hospital]/time-off">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  await requireHospitalUser(slug, { roles: ["Management", "Manager"] });
  const all = await apiFetch<TimeOff[]>(`/api/v1/h/${slug}/admin/time-off`, { session: { kind: "hospital", slug } });
  const waiting = all.filter((x) => x.status === "Requested");
  const rest = all.filter((x) => x.status !== "Requested");

  return (
    <>
      <PageHeader title={t.setup.timeOffTitle} description={t.setup.timeOffDescription} />
      <div className="flex flex-col gap-6">
        <Card title={t.setup.status_Requested}>
          <TimeOffList t={t} items={waiting} timeZone={hospital.timeZoneId} showDoctor
            actions={(item) => ({ approve: decideTimeOff.bind(null, slug, item.id, "approve"), decline: decideTimeOff.bind(null, slug, item.id, "decline") })} />
        </Card>
        <Card>
          <TimeOffList t={t} items={rest} timeZone={hospital.timeZoneId} showDoctor
            actions={(item) => (item.status === "Approved" ? { cancel: decideTimeOff.bind(null, slug, item.id, "cancel") } : {})} />
        </Card>
      </div>
    </>
  );
}
