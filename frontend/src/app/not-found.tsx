import Link from "next/link";
import { getMessages } from "@/i18n";

const t = getMessages();

export default function NotFound() {
  return (
    <main className="mx-auto w-full max-w-xl flex-1 px-6 py-16">
      <h1 className="text-2xl font-semibold">{t.hospitalPublic.notFoundTitle}</h1>
      <p className="mt-2 text-zinc-600">{t.hospitalPublic.notFoundBody}</p>
      <Link href="/" className="mt-6 inline-block text-sky-700 hover:underline">
        HMS
      </Link>
    </main>
  );
}
