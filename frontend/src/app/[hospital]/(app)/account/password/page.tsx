import { ChangePasswordForm } from "@/components/auth/ChangePasswordForm";
import { Alert, ButtonLink, Card, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { requireHospitalUser } from "@/lib/session";
import { changeHospitalPassword } from "../../../actions";

const t = getMessages();

export default async function HospitalPasswordPage({ params }: PageProps<"/[hospital]/account/password">) {
  const { hospital: slug } = await params;
  const user = await requireHospitalUser(slug, { allowPasswordChange: true });
  return (
    <>
      <PageHeader title={t.account.changePasswordTitle} />
      <div className="flex flex-col gap-4">
        {user.mustChangePassword && <Alert tone="warn">{t.account.mustChangeNotice}</Alert>}
        <Card>
          <ChangePasswordForm action={changeHospitalPassword.bind(null, slug)} messages={t.account} pendingText={t.common.saving} />
        </Card>
        {!user.mustChangePassword && (
          <Card title={t.twoStep.title}>
            <p className="mb-3 text-sm text-zinc-500">{t.twoStep.description}</p>
            <ButtonLink href={`/${slug}/account/two-step`} variant="secondary">
              {user.twoStepEnabled ? t.twoStep.title : t.twoStep.turnOn}
            </ButtonLink>
          </Card>
        )}
      </div>
    </>
  );
}
