import { notFound } from "next/navigation";
import { DoctorProfileForm, ScheduleForm, TimeOffForm } from "@/components/hospital/SetupForms";
import { TimeOffList } from "@/components/hospital/TimeOffList";
import { ButtonLink, Card, DescriptionList, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch, apiFetchOrNull } from "@/lib/api/server";
import { ApiError } from "@/lib/api/problem";
import type { DepartmentAdmin, DoctorAdmin, TimeOff } from "@/lib/api/types";
import { formatPhone } from "@/lib/format";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { requireHospitalUser } from "@/lib/session";
import { addTimeOffForDoctor, decideTimeOff, saveSchedule, updateDoctor } from "../../../setup-actions";

const t = getMessages();

export default async function DoctorPage({ params }: PageProps<"/[hospital]/doctors/[id]">) {
  const { hospital: slug, id } = await params;
  const hospital = await hospitalOrNotFound(slug);
  const user = await requireHospitalUser(slug, { roles: ["Management", "Manager"] });
  const session = { kind: "hospital", slug } as const;
  let doctor: DoctorAdmin | null;
  try {
    doctor = await apiFetchOrNull<DoctorAdmin>(`/api/v1/h/${slug}/admin/doctors/${id}`, { session });
  } catch (error) {
    // A manager opening a doctor of another department.
    if (error instanceof ApiError && error.status === 403) notFound();
    throw error;
  }
  if (!doctor) notFound();
  const [departments, timeOff] = await Promise.all([
    user.role === "Management" ? apiFetch<DepartmentAdmin[]>(`/api/v1/h/${slug}/admin/departments`, { session }) : Promise.resolve([]),
    apiFetch<TimeOff[]>(`/api/v1/h/${slug}/admin/time-off?doctorId=${id}`, { session }),
  ]);

  return (
    <>
      <PageHeader title={doctor.fullName} description={`${doctor.specialty} · ${doctor.departmentName}`}
        actions={<ButtonLink href={`/${slug}/doctors`} variant="secondary">{t.common.back}</ButtonLink>} />
      <div className="flex flex-col gap-6">
        <Card>
          <DescriptionList items={[
            { label: t.staff.phone, value: <span dir="ltr">{formatPhone(doctor.phone)}</span> },
            { label: t.setup.registration, value: doctor.registrationNumber },
          ]} />
        </Card>
        {user.role === "Management" && (
          <Card title={t.setup.profile}>
            <DoctorProfileForm action={updateDoctor.bind(null, slug, id)} t={t} departments={departments} doctor={doctor} />
          </Card>
        )}
        <Card title={t.setup.schedule}>
          <ScheduleForm action={saveSchedule.bind(null, slug, id)} t={t} schedule={doctor.schedule} />
        </Card>
        <Card title={t.setup.timeOffTitle}>
          <TimeOffList t={t} items={timeOff} timeZone={hospital.timeZoneId}
            actions={(item) => item.status === "Requested"
              ? { approve: decideTimeOff.bind(null, slug, item.id, "approve"), decline: decideTimeOff.bind(null, slug, item.id, "decline") }
              : item.status === "Approved" ? { cancel: decideTimeOff.bind(null, slug, item.id, "cancel") } : {}} />
          <h3 className="mt-6 mb-2 text-sm font-semibold">{t.setup.addTimeOff}</h3>
          <TimeOffForm action={addTimeOffForDoctor.bind(null, slug, id)} t={t} submitLabel={t.setup.addTimeOff} />
        </Card>
      </div>
    </>
  );
}
