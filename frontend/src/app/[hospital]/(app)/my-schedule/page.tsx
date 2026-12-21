import { TimeOffForm } from "@/components/hospital/SetupForms";
import { TimeOffList } from "@/components/hospital/TimeOffList";
import { WeeklyHoursView } from "@/components/hospital/HoursEditor";
import { Alert, Card, DescriptionList, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import { ApiError } from "@/lib/api/problem";
import type { DoctorAdmin, TimeOff } from "@/lib/api/types";
import { formatMoney } from "@/lib/format";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { requireHospitalUser } from "@/lib/session";
import { cancelMyTimeOff, requestTimeOff } from "../../setup-actions";

const t = getMessages();

export default async function MySchedulePage({ params }: PageProps<"/[hospital]/my-schedule">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  await requireHospitalUser(slug, { roles: ["Doctor"] });
  const session = { kind: "hospital", slug } as const;
  let me: DoctorAdmin;
  try {
    me = await apiFetch<DoctorAdmin>(`/api/v1/h/${slug}/me/doctor`, { session });
  } catch (error) {
    if (error instanceof ApiError && error.code === "no_doctor_profile") {
      return (
        <>
          <PageHeader title={t.setup.myScheduleTitle} />
          <Alert tone="warn">{t.setup.noProfile}</Alert>
        </>
      );
    }
    throw error;
  }
  const timeOff = await apiFetch<TimeOff[]>(`/api/v1/h/${slug}/me/doctor/time-off`, { session });

  return (
    <>
      <PageHeader title={t.setup.myScheduleTitle} description={t.setup.myScheduleDescription} />
      <div className="grid gap-6 lg:grid-cols-2">
        <Card title={t.setup.profile}>
          <DescriptionList items={[
            { label: t.setup.department, value: me.departmentName },
            { label: t.setup.specialty, value: me.specialty },
            { label: t.setup.feeShort, value: formatMoney(me.consultationFee) },
            { label: t.setup.slotMinutes, value: fill(t.setup.minutes, { n: me.slotMinutes }) },
          ]} />
        </Card>
        <Card title={t.setup.schedule}>
          <WeeklyHoursView ranges={me.schedule} t={t} />
        </Card>
        <Card title={t.setup.timeOffTitle} className="lg:col-span-2">
          <TimeOffList t={t} items={timeOff} timeZone={hospital.timeZoneId}
            actions={(item) => (item.status === "Requested" || item.status === "Approved" ? { cancel: cancelMyTimeOff.bind(null, slug, item.id) } : {})} />
          <h3 className="mt-6 mb-2 text-sm font-semibold">{t.setup.requestTimeOff}</h3>
          <TimeOffForm action={requestTimeOff.bind(null, slug)} t={t} submitLabel={t.setup.requestTimeOff} />
        </Card>
      </div>
    </>
  );
}
