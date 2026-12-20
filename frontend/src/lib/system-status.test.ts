import { describe, expect, it, vi } from "vitest";
import { getSystemStatus } from "./system-status";

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json" } });

/** A fake fetch that answers by URL path. */
function fakeFetch(routes: Record<string, () => Response>): typeof fetch {
  return vi.fn(async (input: string | URL | Request) => {
    const path = new URL(String(input)).pathname;
    const route = routes[path];
    if (!route) throw new Error(`unexpected request to ${path}`);
    return route();
  }) as unknown as typeof fetch;
}

const info = () => json({ name: "HMS", version: "0.1.0", serverTimeUtc: "2026-12-20T10:00:00Z" });

describe("getSystemStatus", () => {
  it("reports online with version and a healthy database", async () => {
    const fetchFn = fakeFetch({
      "/api/v1/system/info": info,
      "/health/ready": () => json({ status: "Healthy", checks: [{ name: "database", status: "Healthy" }] }),
    });

    await expect(getSystemStatus("http://api", fetchFn)).resolves.toEqual({
      api: "online",
      version: "0.1.0",
      database: "healthy",
    });
  });

  it("reports an unhealthy database when readiness answers 503", async () => {
    const fetchFn = fakeFetch({
      "/api/v1/system/info": info,
      "/health/ready": () => json({ status: "Unhealthy", checks: [{ name: "database", status: "Unhealthy" }] }, 503),
    });

    await expect(getSystemStatus("http://api", fetchFn)).resolves.toMatchObject({ database: "unhealthy" });
  });

  it("reports offline instead of throwing when the API cannot be reached", async () => {
    const fetchFn = vi.fn(async () => {
      throw new TypeError("fetch failed");
    }) as unknown as typeof fetch;

    await expect(getSystemStatus("http://api", fetchFn)).resolves.toEqual({ api: "offline" });
  });

  it("reports offline when the info endpoint fails", async () => {
    const fetchFn = fakeFetch({
      "/api/v1/system/info": () => json({}, 500),
      "/health/ready": () => json({ status: "Healthy", checks: [] }),
    });

    await expect(getSystemStatus("http://api", fetchFn)).resolves.toEqual({ api: "offline" });
  });
});
