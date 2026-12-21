import Link from "next/link";
import { redirect } from "next/navigation";
import { LoginForm } from "@/components/auth/LoginForm";
import { AuthShell } from "@/components/hospital/AuthShell";
import { fill, getMessages } from "@/i18n";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { getHospitalUser, homeFor } from "@/lib/session";
import { hospitalLogin } from "../actions";

const t = getMessages();

export default async function HospitalLoginPage({ params, searchParams }: PageProps<"/[hospital]/login">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  const user = await getHospitalUser(slug);
  if (user) redirect(homeFor(slug, user));
  const reset = (await searchParams).reset === "1";

  return (
    <AuthShell
      hospitalName={hospital.name}
      title={fill(t.hospitalAuth.loginTitle, { hospital: hospital.name })}
      description={t.hospitalAuth.loginDescription}
      footer={
        <>
          <p>
            {t.hospitalAuth.noAccount}{" "}
            <Link className="font-medium text-sky-700 hover:underline" href={`/${slug}/register`}>
              {t.hospitalAuth.signUp}
            </Link>
          </p>
          <p>
            <Link className="font-medium text-sky-700 hover:underline" href={`/${slug}/forgot-password`}>
              {t.hospitalAuth.forgot}
            </Link>
          </p>
        </>
      }
    >
      <LoginForm action={hospitalLogin.bind(null, slug)} messages={t.login} notice={reset ? t.hospitalAuth.resetDone : undefined} />
    </AuthShell>
  );
}
