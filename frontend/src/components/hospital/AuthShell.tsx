import type { ReactNode } from "react";
import { Card } from "@/components/ui";

/** The narrow centred layout shared by login, sign-up and password reset. */
export function AuthShell({
  hospitalName,
  title,
  description,
  children,
  footer,
}: {
  hospitalName: string;
  title: string;
  description?: string;
  children: ReactNode;
  footer?: ReactNode;
}) {
  return (
    <main className="mx-auto flex w-full max-w-md flex-1 flex-col justify-center px-6 py-12">
      <p className="text-sm font-semibold text-sky-700">{hospitalName}</p>
      <h1 className="mt-1 mb-1 text-2xl font-semibold">{title}</h1>
      {description && <p className="mb-6 text-sm text-zinc-600 dark:text-zinc-400">{description}</p>}
      <Card>{children}</Card>
      {footer && <div className="mt-6 flex flex-col gap-2 text-sm text-zinc-600 dark:text-zinc-400">{footer}</div>}
    </main>
  );
}
