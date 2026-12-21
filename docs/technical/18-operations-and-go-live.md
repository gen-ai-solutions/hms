# 18. Operations and go-live

What it takes to run HMS for real hospitals: backups and restores, settings,
monitoring, the choices still open (hosting and an SMS provider), and a checklist
for the first hospital. **Nothing here has been set up or bought**: hosting and
providers are for the owner to choose; this chapter lays out the options.

## 18.1 Backups

`ops/backup/backup.sh` makes a compressed `pg_dump` (custom format) of the whole
database, checks it can be read back, writes a SHA-256 file beside it, and deletes
backups older than `KEEP_DAYS` (default 14) in that folder.

```bash
# Against the Docker Compose database
HMS_DB_CONTAINER=hms-db-1 ops/backup/backup.sh ./backups

# Against any PostgreSQL (uses PGHOST, PGPORT, PGDATABASE, PGUSER, PGPASSWORD)
PGHOST=db.example.internal PGUSER=hms ops/backup/backup.sh /var/backups/hms
```

- It runs as the database **owner**, so it includes every hospital (row-level
  security does not apply to the owner) and the Data Protection keys (sessions and
  login challenges need them; without them everyone is logged out after a restore,
  which is safe but disruptive).
- A backup is patient data. Store it **encrypted, off the server, with access for
  very few people**, for example in object storage with server-side encryption and
  a separate account. The file is created readable by its owner only.
- Suggested schedule: nightly full backup kept 14 days, plus weekly kept 3 months,
  plus the managed database's own point-in-time recovery where the hosting offers it.

## 18.2 Restoring (and the restore drill)

`ops/backup/restore.sh` restores a backup into an **empty** database and refuses a
database that already has HMS tables, so it cannot overwrite live data by mistake.

```bash
docker compose exec db psql -U hms -c "CREATE DATABASE hms_restore"
HMS_DB_CONTAINER=hms-db-1 PGDATABASE=hms_restore ops/backup/restore.sh backups/hms-hms-20270101T010000Z.dump
```

It checks the SHA-256 file, restores, gives the API's role (`hms_app`) its rights
back and keeps the audit log append-only, then prints the number of hospitals.

**Drill once a month**: restore the newest backup into a scratch database, compare
counts of hospitals, appointments and audit entries with production, then drop it.
A backup that has never been restored is a hope, not a backup. The drill was run
for this stage against the local database: counts of hospitals, appointments,
audit entries and row-level security policies matched, `hms_app` could read
appointments and could not update the audit log, and a second restore into the
same database was refused.

## 18.3 Settings for production

| Setting | Where | Production value |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | API | `Production` (turns off the API reference pages, turns on HSTS and JSON logs) |
| `ConnectionStrings__Hms` | API | `hms_app` role, TLS to the database (`SSL Mode=Require`) |
| `ConnectionStrings__HmsMigrations` | API (or a release job) | Owner role; only where migrations run |
| `Database__ApplyMigrationsOnStartup` | API | `false`; run migrations as a release step instead ([ADR-0008](../decisions/0008-migrations-on-startup-for-development.md)) |
| `Platform__Owner__*` | API | The real owner's phone; a long password; `MustChangePassword=true` for the first login |
| `Notifications__Email__*` | API | The chosen email provider's SMTP host, port, user, password; a sender address on the hospital or platform domain |
| `Notifications__Sms__Provider` | API | `Log` until an SMS adapter is added (18.6) |
| `RateLimiting__*` | API | Defaults (10 logins a minute, 5 reset texts per 15 minutes) |
| `ForwardedHeaders__KnownNetworks` | API | The private network the web app runs in |
| `TRUST_PROXY` | Web | `true` once a proxy in front of the web app sets `X-Forwarded-For` |
| `API_BASE_URL` | Web (build and run) | The API's private address |

Secrets go in the hosting's secret store, never in the repository or an image.

## 18.4 Monitoring

| What | How |
| --- | --- |
| Up or down | `/health/live` (the process) and `/health/ready` (the database too) from the hosting's health checks and an outside uptime check |
| Errors | JSON logs from the API (outside Development) to the hosting's log service; alert on error level |
| Messages | Management's Messages page; alert when failed messages pile up (`notifications` with status `Failed`) |
| Security | Audit log: repeated `LoginFailed` for one account, and `429` responses in the logs |
| Backups | An alert when the nightly backup did not write a file |

## 18.5 Hosting options (to choose; nothing has been bought)

Any option needs: containers for the API and the web app, managed PostgreSQL 17
with automatic backups, TLS, a secret store, and logs.

| Option | Good for | Notes |
| --- | --- | --- |
| One virtual server with Docker Compose, a reverse proxy (Caddy or Nginx) for TLS, nightly `backup.sh` to object storage | A pilot with one or two hospitals | Cheapest and simplest; the owner looks after updates, the database and backups |
| A managed container service and managed PostgreSQL from a large cloud (for example Azure Container Apps with Azure Database for PostgreSQL, or AWS ECS Fargate with Amazon RDS) | Growing to many hospitals | Point-in-time recovery, scaling, managed TLS; costs more |
| A platform-as-a-service with a Postgres add-on | Quick start | Check that PostgreSQL 17, row-level security and private networking are supported |

Before choosing, check where patient data may be stored under current Pakistani
rules and each hospital's own policy, and prefer a region close to the hospitals
for speed. That is a legal question for the owner and their advisers.

## 18.6 Choosing an SMS provider (to choose; nothing has been bought)

Text messages are written to the API log until a provider is connected
([chapter 15](15-reminders-and-messages.md)). Adding one is one class implementing
`IMessageSender` for `MessageChannel.Sms`, chosen by `Notifications:Sms:Provider`.

What to compare:

- Delivery to all Pakistani mobile networks, and delivery reports.
- A registered sender name (branded sender ID) so patients see the hospital's name;
  registration rules and lead times in Pakistan apply.
- Price per message and per sender name, and whether Urdu (Unicode) messages cost
  more (they use more message parts).
- An HTTPS API with an API key, and a sandbox for testing.

Options include a local Pakistani SMS aggregator and an international provider
such as Twilio. The account must be in the platform owner's or hospital's name.

## 18.7 Go-live checklist (first hospital)

**Before**

- [ ] Hosting chosen (18.5); production settings (18.3) in the secret store.
- [ ] The API reachable only from the web app's private network, never from the
      internet; the database reachable only from the API.
- [ ] TLS on the public address; `TRUST_PROXY=true` behind the proxy.
- [ ] Migrations run as a release step against the production database.
- [ ] Platform owner signs in, changes the password, turns on two-step login, and
      stores the recovery codes offline.
- [ ] Data Protection keys protected at rest (for example with a certificate or the
      cloud's key service) so a database copy alone cannot decrypt sessions.
- [ ] Email provider connected and a test message received; SMS provider chosen or
      email-only agreed with the hospital.
- [ ] Nightly backups running, copied off the server, and one restore drill done.
- [ ] Uptime check and error alerts set (18.4).
- [ ] The hospital's management account created; management turns on two-step
      login; management sets hours, holidays, departments, doctors and fees.
- [ ] Staff trained with the user manual for their role; a test day run with made-up
      patients (`node ops/demo/seed-demo.mjs` on a test system).
- [ ] No real patient data in any test system.

**First week**

- [ ] Daily look at the Messages page and the error log.
- [ ] Check the reports match the desk's cash count.
- [ ] Collect questions from each role and update the user manual.

**Every month**

- [ ] Restore drill (18.2).
- [ ] Review the audit log for failed logins and two-step resets.
- [ ] Apply .NET, Node.js and PostgreSQL security updates.

## 18.8 Demo data

`node ops/demo/seed-demo.mjs` creates a made-up hospital through the API, as people
would: the platform owner adds it and its management account; management adds three
departments, four doctors with morning and evening clinics Monday to Saturday, and
six desk patients; the desk books them over the coming week. It prints the logins.
It refuses an `https://` address other than `localhost`, so it is not pointed at a
live system by mistake.
