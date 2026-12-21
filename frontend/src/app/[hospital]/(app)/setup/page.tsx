import { HolidayForm, SettingsForm } from "@/components/hospital/SetupForms";
import { Button, Card, EmptyState, PageHeader } from "@/components/ui";
import { getMessages } from "@/i18n";
import { apiFetch } from "@/lib/api/server";
import type { Holiday, HospitalSettings } from "@/lib/api/types";
import { formatDate } from "@/lib/format";
import { requireHospitalUser } from "@/lib/session";
import { addHoliday, deleteHoliday, saveSettings } from "../../setup-actions";

const t = getMessages();

export default async function SetupPage({ params }: PageProps<"/[hospital]/setup">) {
  const { hospital: slug } = await params;
  await requireHospitalUser(slug, { roles: ["Management"] });
  const session = { kind: "hospital", slug } as const;
  const [settings, holidays] = await Promise.all([
    apiFetch<HospitalSettings>(`/api/v1/h/${slug}/admin/settings`, { session }),
    apiFetch<Holiday[]>(`/api/v1/h/${slug}/admin/holidays`, { session }),
  ]);

  return (
    <>
      <PageHeader title={t.setup.settingsTitle} description={t.setup.settingsDescription} />
      <div className="flex flex-col gap-6">
        <Card>
          <SettingsForm action={saveSettings.bind(null, slug)} t={t} settings={settings} />
        </Card>
        <Card title={t.setup.holidays}>
          <p className="mb-4 text-sm text-zinc-500">{t.setup.holidaysHint}</p>
          {holidays.length === 0 ? (
            <EmptyState>{t.setup.noHolidays}</EmptyState>
          ) : (
            <ul className="mb-4 flex flex-col gap-2 text-sm">
              {holidays.map((h) => (
                <li key={h.id} className="flex items-center justify-between gap-2">
                  <span>
                    <span className="font-medium">{formatDate(`${h.date}T12:00:00Z`)}</span> · {h.name}
                  </span>
                  <form action={deleteHoliday.bind(null, slug, h.id)}>
                    <Button type="submit" variant="ghost">
                      {t.hours.remove}
                    </Button>
                  </form>
                </li>
              ))}
            </ul>
          )}
          <HolidayForm action={addHoliday.bind(null, slug)} t={t} />
        </Card>
      </div>
    </>
  );
}
