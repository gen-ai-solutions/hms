# HMS frontend

Next.js 16 (App Router, TypeScript, Tailwind CSS 4). See the root README for the
whole system and `docs/technical/frontend.md` for how this app is built.

```bash
npm install
npm run dev        # http://localhost:3000, expects the API at http://localhost:5080
npm test           # Vitest unit and component tests
npm run lint
npm run typecheck
npm run build      # production build (standalone output for Docker)
```

Set `API_BASE_URL` if the API runs somewhere else.
