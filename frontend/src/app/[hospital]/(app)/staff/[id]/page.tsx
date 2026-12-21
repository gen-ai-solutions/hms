import { notFound } from "next/navigation";
import { EditStaffForm, StaffActions } from "@/components/hospital/StaffForms";
import { Badge, ButtonLink, Card, DescriptionList, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetchOrNull } from "@/lib/api/server";
import type { StaffSummary } from "@/lib/api/types";
import { formatDateTime, formatPhone } from "@/lib/format";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { requireHospitalUser } from "@/lib/session";
import { changeStaffStatus, resetStaffPassword, resetStaffTwoStep, updateStaff } from "../../../actions";

const t = getMessages();

export default async function StaffPage({ params }: PageProps<"/[hospital]/staff/[id]">) {
  const { hospital: slug, id } = await params;
  const hospital = await hospitalOrNotFound(slug);
  const me = await requireHospitalUser(slug, { roles: ["Management"] });
  const staff = await apiFetchOrNull<StaffSummary>(`/api/v1/h/${slug}/staff/${id}`, { session: { kind: "hospital", slug } });
  if (!staff) notFound();
  const self = staff.id === me.id;

  return (
    <>
      <PageHeader
        title={fill(t.staff.editTitle, { name: staff.fullName })}
        actions={
          <ButtonLink href={`/${slug}/staff`} variant="secondary">
            {t.staff.backToList}
          </ButtonLink>
        }
      />
      <div className="flex flex-col gap-6">
        <Card>
          <DescriptionList
            items={[
              { label: t.staff.phone, value: <span dir="ltr">{formatPhone(staff.phone)}</span> },
              {
                label: t.staff.status,
                value: (
                  <span className="flex gap-1">
                    <Badge tone={staff.isActive ? "good" : "bad"}>{staff.isActive ? t.staff.active : t.staff.disabled}</Badge>
                    {staff.mustChangePassword && <Badge tone="warn">{t.staff.mustChange}</Badge>}
                    {staff.twoStepEnabled && <Badge tone="info">{t.twoStep.title}</Badge>}
                  </span>
                ),
              },
              { label: t.staff.lastLogin, value: staff.lastLoginAt ? formatDateTime(staff.lastLoginAt, hospital.timeZoneId) : t.staff.never },
            ]}
          />
        </Card>
        <Card>
          <EditStaffForm action={updateStaff.bind(null, slug, staff.id)} t={t} staff={staff} />
        </Card>
        {!self && (
          <Card>
            <StaffActions
              t={t}
              staff={staff}
              disable={changeStaffStatus.bind(null, slug, staff.id, "disable")}
              enable={changeStaffStatus.bind(null, slug, staff.id, "enable")}
              resetPassword={resetStaffPassword.bind(null, slug, staff.id)}
              resetTwoStep={resetStaffTwoStep.bind(null, slug, staff.id)}
            />
          </Card>
        )}
      </div>
    </>
  );
}
