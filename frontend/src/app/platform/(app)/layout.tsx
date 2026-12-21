import Link from "next/link";
import { Button } from "@/components/ui";
import { fill, getMessages } from "@/i18n";
import { requirePlatformUser } from "@/lib/session";
import { platformLogout } from "../actions";

const t = getMessages();

export default async function PlatformLayout({ children }: LayoutProps<"/platform">) {
  const user = await requirePlatformUser({ allowPasswordChange: true });
  return (
    <div className="flex flex-1 flex-col bg-zinc-50 dark:bg-black">
      <header className="border-b border-zinc-200 bg-white dark:border-zinc-800 dark:bg-zinc-950">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-6 gap-y-2 px-6 py-3">
          <span className="font-bold">
            HMS <span className="font-normal text-zinc-500">· {t.platform.areaName}</span>
          </span>
          <nav className="flex gap-4 text-sm" aria-label="Main">
            <Link href="/platform/dashboard" className="hover:underline">
              {t.platformReports.nav}
            </Link>
            <Link href="/platform/hospitals" className="hover:underline">
              {t.platform.hospitals}
            </Link>
            <Link href="/platform/account/password" className="hover:underline">
              {t.platform.account}
            </Link>
          </nav>
          <div className="ms-auto flex items-center gap-3 text-sm">
            <span className="text-zinc-500">{fill(t.common.loggedInAs, { name: user.fullName })}</span>
            <form action={platformLogout}>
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
