import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { LoginForm } from "@/components/auth/LoginForm";
import { Card } from "@/components/ui";
import { getMessages } from "@/i18n";
import { getPlatformUser } from "@/lib/session";
import { platformLogin } from "../actions";

const t = getMessages();

export const metadata: Metadata = { title: `${t.platform.loginTitle} · HMS` };

export default async function PlatformLoginPage() {
  if (await getPlatformUser()) redirect("/platform/hospitals");
  return (
    <main className="mx-auto flex w-full max-w-md flex-1 flex-col justify-center px-6 py-12">
      <p className="text-sm font-semibold text-sky-700">HMS · {t.platform.areaName}</p>
      <h1 className="mt-1 mb-1 text-2xl font-semibold">{t.platform.loginTitle}</h1>
      <p className="mb-6 text-sm text-zinc-600 dark:text-zinc-400">{t.platform.loginDescription}</p>
      <Card>
        <LoginForm action={platformLogin} messages={t.login} />
      </Card>
    </main>
  );
}
