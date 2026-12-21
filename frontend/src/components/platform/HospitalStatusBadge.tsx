import { Badge } from "@/components/ui";
import { getMessages } from "@/i18n";
import type { HospitalStatus } from "@/lib/api/types";

const t = getMessages().platform;

export function HospitalStatusBadge({ status }: { status: HospitalStatus }) {
  if (status === "Active") return <Badge tone="good">{t.statusActive}</Badge>;
  if (status === "Paused") return <Badge tone="warn">{t.statusPaused}</Badge>;
  return <Badge tone="bad">{t.statusRemoved}</Badge>;
}
