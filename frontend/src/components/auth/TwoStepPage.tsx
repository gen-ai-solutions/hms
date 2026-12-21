import { Badge, Card, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { SessionArea } from "@/lib/api/cookies";
import type { TwoStepStatus } from "@/lib/api/types";
import { disableTwoStep, enableTwoStep, renewRecoveryCodes, startTwoStepSetup } from "@/app/two-step-actions";
import { TwoStepManage, TwoStepSetupFlow } from "./TwoStepSettings";

const t = getMessages();

/** The two-step login page, the same for the platform owner and for hospital accounts. */
export async function TwoStepPage({ area }: { area: SessionArea }) {
  const path = area.kind === "platform" ? "/api/v1/platform/auth/two-step" : `/api/v1/h/${encodeURIComponent(area.slug)}/auth/two-step`;
  const status = await apiFetch<TwoStepStatus>(path, { session: area });
  return (
    <>
      <PageHeader title={t.twoStep.title} description={t.twoStep.description} />
      <Card>
        <p className="mb-4 flex items-center gap-2 text-sm">
          {t.twoStep.status}: <Badge tone={status.enabled ? "good" : "neutral"}>{status.enabled ? t.twoStep.on : t.twoStep.off}</Badge>
          {status.enabled && <span className="text-zinc-500">{fill(t.twoStep.recoveryLeft, { count: status.recoveryCodesLeft })}</span>}
        </p>
        {status.enabled ? (
          <TwoStepManage renew={renewRecoveryCodes.bind(null, area)} disable={disableTwoStep.bind(null, area)} messages={t.twoStep} />
        ) : (
          <TwoStepSetupFlow start={startTwoStepSetup.bind(null, area)} enable={enableTwoStep.bind(null, area)} messages={t.twoStep} />
        )}
      </Card>
    </>
  );
}
