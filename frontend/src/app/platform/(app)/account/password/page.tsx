import { ChangePasswordForm } from "@/components/auth/ChangePasswordForm";
import { Alert, ButtonLink, Card, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { requirePlatformUser } from "@/lib/session";
import { changePlatformPassword } from "../../../actions";

const t = getMessages();

export default async function PlatformPasswordPage() {
  const user = await requirePlatformUser({ allowPasswordChange: true });
  return (
    <>
      <PageHeader title={t.account.changePasswordTitle} />
      <div className="flex flex-col gap-4">
        {user.mustChangePassword && <Alert tone="warn">{t.account.mustChangeNotice}</Alert>}
        <Card>
          <ChangePasswordForm action={changePlatformPassword} messages={t.account} pendingText={t.common.saving} />
        </Card>
        {!user.mustChangePassword && (
          <Card title={t.twoStep.title}>
            <p className="mb-3 text-sm text-zinc-500">{t.twoStep.description}</p>
            <ButtonLink href={"/platform/account/two-step"} variant="secondary">
              {user.twoStepEnabled ? t.twoStep.title : t.twoStep.turnOn}
            </ButtonLink>
          </Card>
        )}
      </div>
    </>
  );
}
