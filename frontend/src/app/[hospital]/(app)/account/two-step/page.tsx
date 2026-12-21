import { TwoStepPage } from "@/components/auth/TwoStepPage";
import { requireHospitalUser } from "@/lib/session";

export default async function HospitalTwoStepPage({ params }: PageProps<"/[hospital]/account/two-step">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug);
  return <TwoStepPage area={{ kind: "hospital", slug }} />;
}
