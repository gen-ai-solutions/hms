import { notFound } from "next/navigation";
import { HospitalStatusBadge } from "@/components/platform/HospitalStatusBadge";
import { ManagementAccounts } from "@/components/platform/ManagementAccounts";
import { HospitalDetailsForm, PlanForm, StatusActions } from "@/components/platform/HospitalForms";
import { Alert, ButtonLink, Card, DescriptionList, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetchOrNull } from "@/lib/api/server";
import type { HospitalDetails, StaffSummary } from "@/lib/api/types";
import { formatDateTime } from "@/lib/format";
import { requirePlatformUser } from "@/lib/session";
import { changeHospitalPlan, changeHospitalStatus, createManagementAccount, updateHospital } from "../../../actions";

const t = getMessages();

export default async function HospitalPage({ params, searchParams }: PageProps<"/platform/hospitals/[id]">) {
  await requirePlatformUser();
  const { id } = await params;
  const created = (await searchParams).created === "1";
  const hospital = await apiFetchOrNull<HospitalDetails>(`/api/v1/platform/hospitals/${id}`, { session: { kind: "platform" } });
  if (!hospital) notFound();

  const tt = { platform: t.platform, common: t.common };
  const accounts =
    (await apiFetchOrNull<StaffSummary[]>(`/api/v1/platform/hospitals/${id}/management-accounts`, { session: { kind: "platform" } })) ?? [];
  const removed = hospital.status === "Removed";

  return (
    <>
      <PageHeader
        title={hospital.name}
        description={`/${hospital.slug}`}
        actions={
          !removed && (
            <ButtonLink href={`/${hospital.slug}`} variant="secondary" target="_blank">
              {t.platform.publicPage}
            </ButtonLink>
          )
        }
      />
      <div className="flex flex-col gap-6">
        {created && <Alert tone="good">{t.platform.created_ok}</Alert>}
        {hospital.status === "Paused" && <Alert tone="warn">{t.platform.pausedNotice}</Alert>}
        {removed && <Alert tone="bad">{t.platform.removedNotice}</Alert>}

        <Card>
          <DescriptionList
            items={[
              { label: t.platform.status, value: <HospitalStatusBadge status={hospital.status} /> },
              { label: t.platform.plan, value: hospital.plan },
              { label: t.platform.created, value: formatDateTime(hospital.createdAt, hospital.timeZoneId) },
            ]}
          />
        </Card>

        {!removed && (
          <>
            <Card title={t.platform.details}>
              <HospitalDetailsForm action={updateHospital.bind(null, hospital.id)} t={tt} hospital={hospital} />
            </Card>
            <Card title={t.platformAccounts.title}>
              <ManagementAccounts
                t={t}
                accounts={accounts}
                action={createManagementAccount.bind(null, hospital.id)}
                canAdd={hospital.status === "Active"}
              />
            </Card>
            <Card title={t.platform.planAndLimits}>
              <PlanForm action={changeHospitalPlan.bind(null, hospital.id)} t={tt} hospital={hospital} />
            </Card>
            <Card title={t.platform.statusActions}>
              <StatusActions
                t={tt}
                hospital={hospital}
                pause={changeHospitalStatus.bind(null, hospital.id, "pause")}
                resume={changeHospitalStatus.bind(null, hospital.id, "resume")}
                remove={changeHospitalStatus.bind(null, hospital.id, "remove")}
              />
            </Card>
          </>
        )}
      </div>
    </>
  );
}
