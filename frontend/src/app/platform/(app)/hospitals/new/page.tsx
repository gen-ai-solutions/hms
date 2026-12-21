import { HospitalDetailsForm } from "@/components/platform/HospitalForms";
import { Card, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { requirePlatformUser } from "@/lib/session";
import { createHospital } from "../../../actions";

const t = getMessages();

export default async function NewHospitalPage() {
  await requirePlatformUser();
  return (
    <>
      <PageHeader title={t.platform.newHospital} />
      <Card>
        <HospitalDetailsForm action={createHospital} t={{ platform: t.platform, common: t.common }} />
      </Card>
    </>
  );
}
