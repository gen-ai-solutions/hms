import { apiDownload } from "@/lib/api/server";

/**
 * The report as a CSV file. The browser cannot call the API directly (ADR-0012), so this
 * route fetches it with the hospital session and passes the file through. The API checks
 * the role and department scope, and logs the export.
 */
export async function GET(request: Request, { params }: RouteContext<"/[hospital]/reports/export">) {
  const { hospital: slug } = await params;
  const incoming = new URL(request.url).searchParams;
  const query = new URLSearchParams();
  for (const key of ["from", "to", "departmentId"]) {
    const value = incoming.get(key);
    if (value) query.set(key, value);
  }

  const response = await apiDownload(`/api/v1/h/${encodeURIComponent(slug)}/reports/overview.csv?${query}`, { kind: "hospital", slug });
  if (!response.ok) {
    return new Response(response.status === 401 ? "Please log in again." : "The report could not be downloaded.", {
      status: response.status,
      headers: { "Content-Type": "text/plain; charset=utf-8" },
    });
  }

  return new Response(response.body, {
    headers: {
      "Content-Type": "text/csv; charset=utf-8",
      "Content-Disposition": `attachment; filename="appointments-${query.get("from") ?? "last-30-days"}.csv"`,
      "Cache-Control": "no-store",
    },
  });
}
