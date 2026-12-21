import { CreateStaffForm } from "@/components/hospital/StaffForms";
import { ButtonLink, Card, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { requireHospitalUser } from "@/lib/session";
import { createStaff } from "../../../actions";

const t = getMessages();

export default async function NewStaffPage({ params }: PageProps<"/[hospital]/staff/new">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Management"] });
  return (
    <>
      <PageHeader
        title={t.staff.createTitle}
        description={t.staff.createDescription}
        actions={
          <ButtonLink href={`/${slug}/staff`} variant="secondary">
            {t.staff.backToList}
          </ButtonLink>
        }
      />
      <Card>
        <CreateStaffForm action={createStaff.bind(null, slug)} t={t} />
      </Card>
    </>
  );
}
