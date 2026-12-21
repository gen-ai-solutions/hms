import Link from "next/link";
import { redirect } from "next/navigation";
import { RegisterForm } from "@/components/auth/HospitalAuthForms";
import { AuthShell } from "@/components/hospital/AuthShell";
import { fill, getMessages } from "@/i18n";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { getHospitalUser, homeFor } from "@/lib/session";
import { registerPatient } from "../actions";

const t = getMessages();

export default async function RegisterPage({ params }: PageProps<"/[hospital]/register">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  const user = await getHospitalUser(slug);
  if (user) redirect(homeFor(slug, user));

  return (
    <AuthShell
      hospitalName={hospital.name}
      title={t.hospitalAuth.registerTitle}
      description={fill(t.hospitalAuth.registerDescription, { hospital: hospital.name })}
      footer={
        <p>
          {t.hospitalAuth.haveAccount}{" "}
          <Link className="font-medium text-sky-700 hover:underline" href={`/${slug}/login`}>
            {t.login.submit}
          </Link>
        </p>
      }
    >
      <RegisterForm action={registerPatient.bind(null, slug)} t={t} />
    </AuthShell>
  );
}
