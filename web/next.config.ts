import type { NextConfig } from "next";

// The browser talks to this app only; /api/* is forwarded to the .NET server (same origin: no CORS, the
// admin session cookie works). Override the target with API_BASE_URL, e.g. http://server:8080 in Docker.
const apiBaseUrl = process.env.API_BASE_URL ?? "http://localhost:5080";

const nextConfig: NextConfig = {
  // Self-contained server for the Docker image (web/Dockerfile).
  output: "standalone",
  // Agent instructions live in the repo root CLAUDE.md; do not let `next dev` generate a second file.
  agentRules: false,
  experimental: { agentUpgrade: false },
  async rewrites() {
    return [{ source: "/api/:path*", destination: `${apiBaseUrl}/api/:path*` }];
  },
};

export default nextConfig;
