import { Alert, ButtonLink, Card, PageHeader } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { requireHospitalUser } from "@/lib/session";

const t = getMessages();

/** Each role's starting page. Later stages fill these with the day's work. */
export default async function HospitalHome({ params, searchParams }: PageProps<"/[hospital]/home">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  const user = await requireHospitalUser(slug);
  const passwordChanged = (await searchParams).password === "changed";

  const intro = {
    Patient: fill(t.home.patientIntro, { hospital: hospital.name }),
    Doctor: t.home.doctorIntro,
    Manager: t.home.managerIntro,
    Management: t.home.managementIntro,
    PlatformOwner: "",
  }[user.role];

  return (
    <>
      <PageHeader title={fill(t.home.welcome, { name: user.fullName })} description={intro} />
      <div className="flex flex-col gap-4">
        {passwordChanged && <Alert tone="good">{t.account.passwordChanged}</Alert>}
        <Card>
          <div className="flex flex-wrap gap-3">
            {user.role === "Patient" && (
              <>
                <ButtonLink href={`/${slug}/book`}>{t.booking.bookTitle}</ButtonLink>
                <ButtonLink href={`/${slug}/appointments`} variant="secondary">{t.booking.appointmentsTitle}</ButtonLink>
                <ButtonLink href={`/${slug}/records`} variant="secondary">{t.home.myRecords}</ButtonLink>
              </>
            )}
            {(user.role === "Manager" || user.role === "Management") && (
              <>
                <ButtonLink href={`/${slug}/desk`} variant={user.role === "Manager" ? "primary" : "secondary"}>{t.booking.deskTitle}</ButtonLink>
                <ButtonLink href={`/${slug}/desk/queues`} variant="secondary">{t.clinic.queuesTitle}</ButtonLink>
                <ButtonLink href={`/${slug}/reports`} variant={user.role === "Management" ? "primary" : "secondary"}>{t.reports.title}</ButtonLink>
              </>
            )}
            {user.role === "Doctor" && (
              <>
                <ButtonLink href={`/${slug}/clinic`}>{t.clinic.myDayTitle}</ButtonLink>
                <ButtonLink href={`/${slug}/my-schedule`} variant="secondary">{t.setup.navMySchedule}</ButtonLink>
              </>
            )}
            {user.role === "Management" && (
              <>
                <ButtonLink href={`/${slug}/staff`} variant="secondary">{t.home.manageStaff}</ButtonLink>
                <ButtonLink href={`/${slug}/audit`} variant="secondary">
                  {t.home.viewAudit}
                </ButtonLink>
              </>
            )}
          </div>
          <p className="mt-4 text-sm text-zinc-500">{t.home.comingSoon}</p>
        </Card>
      </div>
    </>
  );
}
