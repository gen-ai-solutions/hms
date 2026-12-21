/**
 * Session cookie names and Set-Cookie parsing.
 *
 * The API issues one cookie, `hms_session`. The web app stores it under a name per
 * area (`hms_s_platform`, `hms_s_<hospital>`) and only for that area's path, so a person
 * can be signed in to two hospitals in one browser and a cookie never leaks to another
 * hospital's pages.
 */

export const API_COOKIE = "hms_session";

export type SessionArea = { kind: "platform" } | { kind: "hospital"; slug: string };

export function cookieNameFor(area: SessionArea): string {
  return area.kind === "platform" ? "hms_s_platform" : `hms_s_${area.slug}`;
}

export function cookiePathFor(area: SessionArea): string {
  return area.kind === "platform" ? "/platform" : `/${area.slug}`;
}

export type ParsedCookie = { name: string; value: string; expires?: Date };

/** Parses one Set-Cookie header value. Returns null if it cannot be read. */
export function parseSetCookie(header: string): ParsedCookie | null {
  const [pair, ...attributes] = header.split(";");
  const eq = pair.indexOf("=");
  if (eq <= 0) return null;
  const name = pair.slice(0, eq).trim();
  const value = pair.slice(eq + 1).trim();
  let expires: Date | undefined;
  for (const attribute of attributes) {
    const [key, ...rest] = attribute.split("=");
    if (key.trim().toLowerCase() === "expires") {
      const date = new Date(rest.join("=").trim());
      if (!Number.isNaN(date.getTime())) expires = date;
    }
  }
  return { name, value, expires };
}
