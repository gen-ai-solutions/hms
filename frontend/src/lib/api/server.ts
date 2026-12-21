import "server-only";
import { cookies, headers as requestHeaders } from "next/headers";
import { apiBaseUrl } from "@/lib/system-status";
import { API_COOKIE, cookieNameFor, cookiePathFor, parseSetCookie, type SessionArea } from "./cookies";
import { ApiError, toProblem } from "./problem";

/**
 * The only way screens talk to the API. Runs on the Next.js server: it forwards the
 * area's session cookie, and the browser never calls the API directly (ADR-0012).
 */

type Options = {
  method?: "GET" | "POST" | "PUT" | "DELETE";
  body?: unknown;
  /** Whose session to send. Omit for anonymous calls. */
  session?: SessionArea;
  /** Copy a new session cookie from the API onto the browser (login). Server actions only. */
  storeSession?: SessionArea;
};

/**
 * The browser's address, for the API's rate limits, session list and audit log. Only when
 * TRUST_PROXY=true: then a proxy in front of this app (a load balancer) sets X-Forwarded-For,
 * and its last entry is the one it saw. Without such a proxy anyone could write that header,
 * so nothing is passed on and the API sees this server's address (ADR-0049).
 */
export async function clientAddress(): Promise<string | null> {
  if (process.env.TRUST_PROXY !== "true") return null;
  const forwarded = (await requestHeaders()).get("x-forwarded-for");
  const last = forwarded?.split(",").at(-1)?.trim();
  return last && /^[0-9a-fA-F:.]{2,45}$/.test(last) ? last : null;
}

export async function apiFetch<T>(path: string, options: Options = {}): Promise<T> {
  const headers: Record<string, string> = { Accept: "application/json" };
  const client = await clientAddress();
  if (client) headers["X-Forwarded-For"] = client;
  if (options.body !== undefined) headers["Content-Type"] = "application/json";

  if (options.session) {
    const value = (await cookies()).get(cookieNameFor(options.session))?.value;
    if (value) headers.Cookie = `${API_COOKIE}=${value}`;
  }

  let response: Response;
  try {
    response = await fetch(`${apiBaseUrl()}${path}`, {
      method: options.method ?? "GET",
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      cache: "no-store",
      signal: AbortSignal.timeout(15000),
    });
  } catch {
    throw new ApiError(toProblem(0, null));
  }

  if (options.storeSession) {
    await storeSessionCookie(response, options.storeSession);
  }

  const text = await response.text();
  let body: unknown = null;
  if (text) {
    try {
      body = JSON.parse(text);
    } catch {
      body = null;
    }
  }

  if (!response.ok) {
    throw new ApiError(toProblem(response.status, body));
  }

  return body as T;
}

/**
 * Fetches a file (such as a CSV export) with the area's session and returns the API's
 * response as it is, so a route handler can pass it to the browser unchanged.
 */
export async function apiDownload(path: string, session: SessionArea): Promise<Response> {
  const value = (await cookies()).get(cookieNameFor(session))?.value;
  const client = await clientAddress();
  return fetch(`${apiBaseUrl()}${path}`, {
    headers: { ...(value ? { Cookie: `${API_COOKIE}=${value}` } : {}), ...(client ? { "X-Forwarded-For": client } : {}) },
    cache: "no-store",
    signal: AbortSignal.timeout(30000),
  });
}

/** Like apiFetch, but a 401 or 404 becomes null instead of an error. */
export async function apiFetchOrNull<T>(path: string, options: Options = {}): Promise<T | null> {
  try {
    return await apiFetch<T>(path, options);
  } catch (error) {
    if (error instanceof ApiError && (error.status === 401 || error.status === 404)) return null;
    throw error;
  }
}

async function storeSessionCookie(response: Response, area: SessionArea) {
  const parsed = response.headers
    .getSetCookie()
    .map(parseSetCookie)
    .find((c) => c?.name === API_COOKIE);
  if (!parsed) return;
  (await cookies()).set(cookieNameFor(area), parsed.value, {
    httpOnly: true,
    // Lax, not Strict: a link from a reminder email should open the page signed in.
    // Server actions check the request origin, which covers cross-site form posts.
    sameSite: "lax",
    secure: process.env.NODE_ENV === "production",
    path: cookiePathFor(area),
    expires: parsed.expires,
  });
}

export async function clearSession(area: SessionArea) {
  (await cookies()).set(cookieNameFor(area), "", { path: cookiePathFor(area), maxAge: 0 });
}
