import type { Metadata } from "next";
import { defaultLocale, directionOf, getMessages } from "@/i18n";
import "./globals.css";

const messages = getMessages(defaultLocale);

export const metadata: Metadata = {
  title: `${messages.app.name} · ${messages.app.tagline}`,
  description: messages.app.description,
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  // lang and dir come from the locale, so switching to Urdu flips the whole layout.
  return (
    <html lang={defaultLocale} dir={directionOf(defaultLocale)} className="h-full antialiased">
      <body className="flex min-h-full flex-col">{children}</body>
    </html>
  );
}
