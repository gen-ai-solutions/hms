/**
 * Reads the API's health and version for the status card on the home screen.
 * Runs on the Next.js server, which reaches the API directly at API_BASE_URL.
 */

export type DependencyHealth = "healthy" | "unhealthy" | "unknown";

export type SystemStatus =
  | { api: "online"; version: string; database: DependencyHealth }
  | { api: "offline" };

type HealthBody = { status: string; checks: { name: string; status: string }[] };
type InfoBody = { name: string; version: string; serverTimeUtc: string };

const TIMEOUT_MS = 3000;

export function apiBaseUrl(): string {
  return process.env.API_BASE_URL ?? "http://localhost:5080";
}

/**
 * Never throws: any failure (API down, timeout, bad JSON) becomes `{ api: "offline" }`,
 * so the home screen always renders.
 */
export async function getSystemStatus(
  baseUrl: string = apiBaseUrl(),
  fetchFn: typeof fetch = fetch,
): Promise<SystemStatus> {
  try {
    const [infoResponse, readyResponse] = await Promise.all([
      fetchFn(`${baseUrl}/api/v1/system/info`, { signal: AbortSignal.timeout(TIMEOUT_MS) }),
      fetchFn(`${baseUrl}/health/ready`, { signal: AbortSignal.timeout(TIMEOUT_MS) }),
    ]);

    if (!infoResponse.ok) {
      return { api: "offline" };
    }

    const info = (await infoResponse.json()) as InfoBody;
    return { api: "online", version: info.version, database: await databaseHealth(readyResponse) };
  } catch {
    return { api: "offline" };
  }
}

/** /health/ready answers 503 with the same JSON body when a check fails. */
async function databaseHealth(response: Response): Promise<DependencyHealth> {
  try {
    const body = (await response.json()) as HealthBody;
    const check = body.checks.find((c) => c.name === "database");
    if (!check) return "unknown";
    return check.status === "Healthy" ? "healthy" : "unhealthy";
  } catch {
    return "unknown";
  }
}
