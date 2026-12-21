import { TwoStepPage } from "@/components/auth/TwoStepPage";
import { requirePlatformUser } from "@/lib/session";

export default async function PlatformTwoStepPage() {
  await requirePlatformUser();
  return <TwoStepPage area={{ kind: "platform" }} />;
}
