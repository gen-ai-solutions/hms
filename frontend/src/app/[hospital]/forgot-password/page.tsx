import Link from "next/link";
import { ForgotPasswordForm } from "@/components/auth/HospitalAuthForms";
import { AuthShell } from "@/components/hospital/AuthShell";
import { getMessages } from "@/i18n";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { requestResetCode } from "../actions";

const t = getMessages();

export default async function ForgotPasswordPage({ params }: PageProps<"/[hospital]/forgot-password">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  return (
    <AuthShell
      hospitalName={hospital.name}
      title={t.hospitalAuth.forgotTitle}
      description={t.hospitalAuth.forgotDescription}
      footer={
        <>
          <p>
            <Link className="font-medium text-sky-700 hover:underline" href={`/${slug}/reset-password`}>
              {t.hospitalAuth.haveCode}
            </Link>
          </p>
          <p>{t.hospitalAuth.staffNote}</p>
        </>
      }
    >
      <ForgotPasswordForm action={requestResetCode.bind(null, slug)} t={t} />
    </AuthShell>
  );
}
