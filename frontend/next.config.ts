import type { NextConfig } from "next";

/**
 * Where the .NET API lives, as seen from the Next.js server.
 * Local development: http://localhost:5080. Docker Compose: http://api:8080.
 *
 * Rewrites are written into the build output, so for a production build this
 * value must be set when `next build` runs (the Dockerfile passes it as a build arg).
 */
const apiBaseUrl = process.env.API_BASE_URL ?? "http://localhost:5080";

const nextConfig: NextConfig = {
  // Cache Components is off: nearly every screen is per user and per request, and
  // "nothing cached unless asked" is already the default for fetch. See ADR-0019.
  // Produces a small self-contained server in .next/standalone for the Docker image.
  output: "standalone",
  // Don't advertise the framework in response headers.
  poweredByHeader: false,
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
  /**
   * The browser only ever talks to this Next.js origin. Calls to /api/* and
   * /health/* are forwarded to the .NET API. Keeping one origin means no CORS
   * setup, and the login cookie added in Stage 2 stays first-party.
   */
  async rewrites() {
    return [
      { source: "/api/:path*", destination: `${apiBaseUrl}/api/:path*` },
      { source: "/health/:path*", destination: `${apiBaseUrl}/health/:path*` },
    ];
  },
};

export default nextConfig;
