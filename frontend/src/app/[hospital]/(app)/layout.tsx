import Link from "next/link";
import { Button } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import type { UserRole } from "@/lib/api/types";
import { hospitalOrNotFound } from "@/lib/hospital-page";
import { requireHospitalUser } from "@/lib/session";
import { hospitalLogout } from "../actions";

const t = getMessages();

/** What each role sees in the top bar. Pages and the API check roles again. */
function navFor(slug: string, role: UserRole) {
  const items = [{ href: `/${slug}/home`, label: t.nav.home }];
  if (role === "Patient") {
    items.push(
      { href: `/${slug}/book`, label: t.booking.navBook },
      { href: `/${slug}/appointments`, label: t.booking.navAppointments },
      { href: `/${slug}/visits`, label: t.visits.navMyVisits },
      { href: `/${slug}/records`, label: t.nav.records },
    );
  }
  if (role === "Manager" || role === "Management") {
    items.push(
      { href: `/${slug}/desk`, label: t.booking.navDesk },
      { href: `/${slug}/desk/queues`, label: t.clinic.navQueues },
      { href: `/${slug}/desk/patients`, label: t.booking.navPatients },
      { href: `/${slug}/reports`, label: t.reports.nav },
    );
  }
  if (role === "Management") {
    items.push(
      { href: `/${slug}/setup`, label: t.setup.navSetup },
      { href: `/${slug}/departments`, label: t.setup.navDepartments },
      { href: `/${slug}/doctors`, label: t.setup.navDoctors },
      { href: `/${slug}/time-off`, label: t.setup.navTimeOff },
      { href: `/${slug}/staff`, label: t.nav.staff },
      { href: `/${slug}/messages`, label: t.messages.nav },
      { href: `/${slug}/audit`, label: t.nav.audit },
    );
  }
  if (role === "Manager") {
    items.push({ href: `/${slug}/doctors`, label: t.setup.navDoctors }, { href: `/${slug}/time-off`, label: t.setup.navTimeOff });
  }
  if (role === "Doctor") {
    items.push({ href: `/${slug}/clinic`, label: t.clinic.navMyDay }, { href: `/${slug}/my-schedule`, label: t.setup.navMySchedule });
  }
  items.push({ href: `/${slug}/account/password`, label: t.nav.account });
  return items;
}

export default async function HospitalAppLayout({ children, params }: LayoutProps<"/[hospital]">) {
  const { hospital: slug } = await params;
  const hospital = await hospitalOrNotFound(slug);
  const user = await requireHospitalUser(slug, { allowPasswordChange: true });
  const nav = user.mustChangePassword ? [] : navFor(slug, user.role);

  return (
    <div className="flex flex-1 flex-col bg-zinc-50 dark:bg-black">
      <header className="border-b border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-950">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-6 gap-y-2 px-6 py-3">
          <span className="font-bold">
            {hospital.name} <span className="font-normal text-zinc-500">· {t.roles[user.role]}</span>
          </span>
          <nav className="flex flex-wrap gap-4 text-sm" aria-label="Main">
            {nav.map((item) => (
              <Link key={item.href} href={item.href} className="hover:underline">
                {item.label}
              </Link>
            ))}
          </nav>
          <div className="ms-auto flex items-center gap-3 text-sm">
            <span className="text-zinc-500">{fill(t.common.loggedInAs, { name: user.fullName })}</span>
            <form action={hospitalLogout.bind(null, slug)}>
              <Button variant="ghost" type="submit">
                {t.common.logout}
              </Button>
            </form>
          </div>
        </div>
      </header>
      <main className="mx-auto w-full max-w-6xl flex-1 px-6 py-8">{children}</main>
    </div>
  );
}
