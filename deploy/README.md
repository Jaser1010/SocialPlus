# Deploying the SocialPlus API

This folder documents how to run the API outside a development machine. The app is a
single ASP.NET Core container that needs **PostgreSQL** and **Redis**; Seq is optional.

Everything here was validated in two ways: `dotnet build -c Release` against .NET SDK
10.0.300, and a real `docker build` plus `docker compose -f docker-compose.prod.yml up`
run. On that live stack we verified `/health` (PostgreSQL + Redis healthy), `/scalar`,
`/openapi/v1.json`, `/hangfire` returning 404 while disabled, register returning a JWT,
a protected route returning 401 without a token and 201 with one, allowed/disallowed CORS
origins, and uploads writing as the non-root `app` user (uid 1654).

---

## What the deployment setup changes

The repository previously could not be deployed as-is. These were fixed:

| Problem | Fix |
| --- | --- |
| `Dockerfile` copied `SocialPluse.Presentation/*.csproj`, a project that does not exist, so `docker build` failed | Removed the stale `COPY`; the image now builds only the real projects |
| EF Core migrations ran only in Development, so production started with an empty schema | Migrations run on startup by default (`Database__ApplyMigrationsOnStartup`), opt-out supported |
| Scalar/OpenAPI were Development-only, so `/scalar` 404'd in production | Enabled by default in all environments (`ApiDocs__Enabled`), can be disabled |
| CORS was hard-coded to `http://localhost:5173` | Configurable via `Cors__AllowedOrigins` (comma-separated or indexed) |
| Hangfire dashboard was mapped with an empty authorization list | Development-only by default; when enabled elsewhere it requires an authenticated `Admin` |
| JWT key defaulted to a `CHANGE_ME` placeholder and was never checked | Startup fails outside Development if the key is missing, too short, or still the placeholder |
| `UseHttpsRedirection` behind a proxy with no forwarded-header handling | Forwarded headers (`X-Forwarded-For/Proto/Host`) are trusted and applied first |
| Seq was a required sink pointing at `http://seq:80` | Seq is optional and only attached when `Seq__ServerUrl` is set |
| Uploads wrote into the app directory as a non-root user | `/app/uploads` is created and owned by the app user in the image |
| Managed platforms set `PORT`, `DATABASE_URL`, `REDIS_URL` | `PORT` is honored; `postgres://`/`postgresql://` and `redis://`/`rediss://` URLs are converted automatically |

---

## Configuration reference

Secrets are supplied as environment variables. ASP.NET Core maps `__` to `:` in config keys,
so `ConnectionStrings__Postgres` sets `ConnectionStrings:Postgres`.

| Variable | Required | Default | Notes |
| --- | --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | yes | `Production` (set by platform files) | Must be `Production` on a real host |
| `ConnectionStrings__Postgres` | yes | — | `Host=...;Port=5432;Database=...;Username=...;Password=...` or a `postgres://` URL |
| `ConnectionStrings__Redis` | yes | — | `host:6379` or `redis://` / `rediss://` URL |
| `Jwt__Key` | yes | — | **At least 32 characters, not `CHANGE_ME`.** `openssl rand -base64 48` |
| `Jwt__Issuer` | yes | `SocialPlus` | Must match tokens you issue |
| `Jwt__Audience` | yes | `SocialPlus` | Must match tokens you issue |
| `Jwt__ExpiryMinutes` | no | `60` | Access-token lifetime |
| `Cors__AllowedOrigins` | no | empty | Comma-separated browser origins allowed with credentials, e.g. `https://app.example.com`. Empty = same-origin only. `*` is supported (credentials are echoed per-origin) |
| `ApiDocs__Enabled` | no | `true` | Serves `/openapi/v1.json` and `/scalar` |
| `Database__ApplyMigrationsOnStartup` | no | `true` | Set `false` when several replicas share one database or you run migrations separately |
| `Hangfire__DashboardEnabled` | no | `false` in Production | When `true`, `/hangfire` requires an authenticated user in the `Admin` role |
| `Seq__ServerUrl` | no | empty | e.g. `http://seq:80`; leave empty to disable Seq |
| `PORT` | no | — | Honored if `ASPNETCORE_HTTP_PORTS`/`ASPNETCORE_URLS` are unset |
| `DATABASE_URL` | no | — | Fallback used when `ConnectionStrings__Postgres` is empty |
| `REDIS_URL` | no | — | Fallback used when `ConnectionStrings__Redis` is empty |

> **Generate a JWT key:** `openssl rand -base64 48`, or in PowerShell:
> `[Convert]::ToBase64String((1..48 | ForEach-Object { Get-Random -Maximum 256 }))`

---

## Option 1 — Docker Compose (any VPS, fastest verification)

Requires Docker with Compose v2.

```bash
cp .env.example .env
# edit .env: set JWT_KEY and POSTGRES_PASSWORD (and CORS_ALLOWED_ORIGINS if you have a frontend)
docker compose -f docker-compose.prod.yml up -d --build
docker compose -f docker-compose.prod.yml ps
```

Then:

```bash
curl -i http://localhost:8080/health
# -> HTTP/1.1 200 OK  {"status":"Healthy", ...}
```

Open `http://localhost:8080/scalar` for the API reference.

Enable Seq logging too:

```bash
# set SEQ_SERVER_URL=http://seq:80 in .env first
docker compose -f docker-compose.prod.yml --profile logging up -d --build
# Seq UI: http://localhost:5341
```

Logs: `docker compose -f docker-compose.prod.yml logs -f api`.
Stop: `docker compose -f docker-compose.prod.yml down` (add `-v` to drop data volumes).

---

## Option 2 — Railway (recommended)

Railway builds the Dockerfile directly and has one-click Postgres and Redis.

1. Create a project and deploy this repository. Railway detects `SocialPluse.Web/Dockerfile`.
   If it does not, set **Build → Dockerfile Path** to `SocialPluse.Web/Dockerfile` and the
   build context to the repository root.
2. Add **PostgreSQL** and **Redis** from **New → Database**.
3. Open the API service → **Variables** and add:

   | Variable | Value |
   | --- | --- |
   | `ASPNETCORE_ENVIRONMENT` | `Production` |
   | `Jwt__Key` | a 32+ character secret |
   | `Jwt__Issuer` | `SocialPlus` |
   | `Jwt__Audience` | `SocialPlus` |
   | `ConnectionStrings__Postgres` | `${{Postgres.DATABASE_URL}}` |
   | `ConnectionStrings__Redis` | `${{Redis.REDIS_URL}}` |
   | `Cors__AllowedOrigins` | `https://your-frontend.example.com` (optional) |

   To expose the service publicly, click **Settings → Networking → Generate Domain**.
4. Deploy. Confirm `https://<domain>/health` and `https://<domain>/scalar`.

Railway injects `PORT`; the app binds it automatically.

---

## Option 3 — Render (Blueprint)

`render.yaml` at the repository root defines the web service, PostgreSQL, and Key Value
(Redis). The API accepts Render's connection-string URLs directly.

1. Push the repo to GitHub.
2. Render dashboard → **New → Blueprint** → select the repo.
3. Review the generated resources and apply.
4. After the first deploy, set `Cors__AllowedOrigins` to your frontend origin if needed.

Free instances sleep when idle; the first request after a sleep is slow. Free Postgres
expires after 30 days.

---

## Option 4 — Fly.io

`fly.toml` is included. PostgreSQL is provided by Fly; Redis is not, so use Upstash.

```bash
fly launch --no-deploy --copy-config          # if you want to regenerate config
fly postgres create
fly postgres attach --app socialplus-api <pg-app-name>   # sets DATABASE_URL
fly secrets set Jwt__Key="$(openssl rand -base64 48)"
fly secrets set REDIS_URL="rediss://default:<password>@<host>:6379"
fly deploy
fly open /health
```

`DATABASE_URL` is read automatically; no separate `ConnectionStrings__Postgres` is needed.
The included health check polls `/health` every 30 seconds.

---

## Smoke tests

Run these after any deploy and treat a failure as a failed deploy:

```bash
BASE=https://your-domain
curl -fsS "$BASE/health" | jq .                       # status Healthy
curl -fsS "$BASE/openapi/v1.json" > /dev/null         # docs spec reachable
curl -s -o /dev/null -w "%{http_code}\n" "$BASE/swagger"   # 404 expected (we use Scalar)
curl -s -o /dev/null -w "%{http_code}\n" "$BASE/hangfire"  # 404/401 expected
```

Register and log in to prove JWT configuration is correct end-to-end:

```bash
curl -fsS -X POST "$BASE/api/auth/register" \
  -H "Content-Type: application/json" \
  -d '{"email":"smoke@example.com","username":"smoke","password":"Passw0rd!","confirmPassword":"Passw0rd!"}' | jq .
```

The exact register payload is defined by the validators in `SocialPluse.Shared/Validators`.
If validation rejects the payload, adjust field names to match the request DTO.

---

## Post-deploy checklist

- [ ] `/health` returns `Healthy` (this checks both PostgreSQL and Redis).
- [ ] `/scalar` loads and the OpenAPI document is listed.
- [ ] Register + login returns a JWT.
- [ ] A protected endpoint returns `401` without a token and `200` with one.
- [ ] `/hangfire` is not publicly accessible.
- [ ] No secrets appear in logs.
- [ ] Set `Cors__AllowedOrigins` to the real frontend origin (not `*` with credentials).
- [ ] Replace the local uploads volume with object storage (S3/R2) before real traffic; local
      disk is ephemeral on most PaaS instances.

---

## Notes and limitations

- **Media uploads** use `LocalMediaService` and write to `/app/uploads`. On platforms with an
  ephemeral filesystem, uploads disappear on redeploy. Mount a volume (as Docker Compose does)
  or replace the service with S3-compatible storage.
- **Hangfire dashboard** needs an `Admin` role to be useful in production. There is no seeded
  admin user, so enabling it without one makes the dashboard unreachable by design.
- **Migrations on startup** assume one instance. Set `Database__ApplyMigrationsOnStartup=false`
  and run `dotnet ef database update` (or a migration job) when scaling out.
- **`Microsoft.OpenApi` 2.0.0** is currently reported by NuGet audit as having a known
  vulnerability (transitive dependency of the OpenAPI tooling). Track an upgrade separately.
- The Docker build and the Compose stack were verified locally; Railway, Render, and Fly
  configurations were written to each platform's documented format but not deployed here.
