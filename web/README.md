# Web dashboard

Next.js (App Router) + TypeScript (strict) + Tailwind CSS 4 + shadcn/ui + TanStack Query. Charts (Recharts) come with the cost/overview pages.
Node version: see [`.nvmrc`](../.nvmrc) (`engines` is pinned to Node 24, `.npmrc` has `engine-strict`).

```bash
cd web
npm ci
npm run dev          # http://localhost:3000, /api/* is forwarded to the server (API_BASE_URL, default http://localhost:5080)
npm run lint && npm run typecheck && npm test && npm run build
npm run format       # Prettier (with the Tailwind class sorter)
```

## Version choices

- **TypeScript 6.0.3, not 7.x:** `typescript-eslint` and `eslint-config-next` declare `typescript: >=4.8.4 <6.1.0` in `peerDependencies`. 6.0.3 is the newest version in that range. Move to 7 when both widen it.
- **ESLint 9.39.x, not 10:** `eslint-plugin-react` and `eslint-plugin-import` (dependencies of `eslint-config-next`) do not list ESLint 10 as a peer yet. npm prints a "no longer supported" notice for 9.x; revisit when the plugins support 10.

## Docker

`Dockerfile` builds the standalone output. Next.js writes the `/api` rewrite target into the build, so `API_BASE_URL` is a **build argument** (default `http://server:8080`, the compose service). Changing only the environment variable of a running container has no effect on the rewrite.

## Windows note

Vitest fails with "failed to find the runner" when the shell's current directory is spelled with a lowercase drive letter (`c:\...`). Start the terminal in `C:\...` (uppercase). CI runs on Linux and is not affected.

## Auth

The server owns the session (ADR 0005). `(app)/layout.tsx` is a server component: it forwards the browser's cookie to `GET /api/v1/auth/me` (`src/lib/server-session.ts`) and redirects to `/login` without a valid session. In the browser, use `apiFetch` (`src/lib/api.ts`) for API calls: a 401 sends the user to `/login`. Do not use it for the login call itself.

## Layout

- `src/app`: routes (App Router). `src/components`: app components, `src/components/ui`: shadcn/ui (add more with `npx shadcn@<version> add <name>`).
- `src/lib`: helpers. Tests sit next to the code (`*.test.tsx`).
