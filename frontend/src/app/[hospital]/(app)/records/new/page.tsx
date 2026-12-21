import { AddFamilyMemberForm } from "@/components/hospital/PatientForms";
import { Card, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { requireHospitalUser } from "@/lib/session";
import { addFamilyMember } from "../../../actions";

const t = getMessages();

export default async function AddFamilyMemberPage({ params }: PageProps<"/[hospital]/records/new">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Patient"] });
  return (
    <>
      <PageHeader title={t.records.addMember} description={t.records.addMemberDescription} />
      <Card>
        <AddFamilyMemberForm action={addFamilyMember.bind(null, slug)} t={t} />
      </Card>
    </>
  );
}
