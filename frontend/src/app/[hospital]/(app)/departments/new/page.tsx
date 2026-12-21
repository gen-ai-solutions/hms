import { DepartmentForm } from "@/components/hospital/SetupForms";
import { Card, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { requireHospitalUser } from "@/lib/session";
import { createDepartment } from "../../../setup-actions";

const t = getMessages();

export default async function NewDepartmentPage({ params }: PageProps<"/[hospital]/departments/new">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Management"] });
  return (
    <>
      <PageHeader title={t.setup.addDepartment} />
      <Card>
        <DepartmentForm action={createDepartment.bind(null, slug)} t={t} />
      </Card>
    </>
  );
}
