import { ResetPasswordForm } from "@/components/auth/HospitalAuthForms";
import { AuthShell } from "@/components/hospital/AuthShell";
import { Alert } from "@/components/ui";
import { getMessages } from "@/i18n";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { resetPassword } from "../actions";

const t = getMessages();

export default async function ResetPasswordPage({ params, searchParams }: PageProps<"/[hospital]/reset-password">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  const query = await searchParams;
  const phone = typeof query.phone === "string" ? query.phone : undefined;
  return (
    <AuthShell hospitalName={hospital.name} title={t.hospitalAuth.resetTitle}>
      <div className="flex flex-col gap-4">
        {query.sent === "1" && <Alert tone="info">{t.hospitalAuth.codeSent}</Alert>}
        <ResetPasswordForm action={resetPassword.bind(null, slug)} t={t} phone={phone} />
      </div>
    </AuthShell>
  );
}
