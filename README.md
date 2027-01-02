# Vire

**Understand your money, save more and decide with peace of mind.**

Vire is a personal finance app for people and families, designed for your phone first.

> **Status:** early development. You can create an account with a confirmed email, sign in, sign out, reset a forgotten password and delete your account. The money features are not built yet, and there is no public demo.

## What's coming first

- Add expenses and income in seconds, or just the month's total.
- See what comes in, what goes out and what's left.
- Get short lessons and a weekly tip based on your own numbers.
- Receive a daily summary, if you want one, at the time you choose.
- Start with a simple setup and show only what you need.
- Add expenses offline and download your data in Excel.

Later versions will add savings goals and family groups. Progress is tracked in [GitHub Issues](https://github.com/luisbarcelor/vire/issues).

## Tech stack

- **Backend:** ASP.NET Core on .NET 11 (C#)
- **Frontend:** React with TypeScript and Vite, planned as an installable PWA
- **Database:** PostgreSQL, with Entity Framework Core
- **Accounts:** ASP.NET Core Identity, with a secure cookie
- **Emails:** sent over SMTP with MailKit, through Resend in production and Mailpit in development
- **Hosting:** Docker Compose on a small Arm server, with Caddy for HTTPS

## Running it locally

You need the .NET 11 SDK, Node.js 26 and Docker with Compose. Run each part in its own terminal, from the project root:

```bash
# Database, and a mail server for development
docker compose up -d

# Create or update its tables: the first time, and after pulling new migrations
cd api
dotnet tool restore
dotnet ef database update --project Vire.Api
cd ..

# API, at http://localhost:5043
dotnet run --project api/Vire.Api

# Web, at http://localhost:5173
cd web
npm install
npm run dev
```

Emails sent in development are never delivered. Read them at http://localhost:8025. To send one:

```bash
dotnet run --project api/Vire.Api -- send-test-email me@example.com
```

Run the tests with `dotnet test --solution api/Vire.slnx` and, from `web`, `npm test`. The API tests start their own database and mail server, so Docker must be running.

### Production setup

In production, Caddy serves the web app over HTTPS and sends `/api` calls to the API. Database changes are applied before the API starts. To try it locally, with ports 80 and 443 free:

```bash
docker build -t ghcr.io/luisbarcelor/vire-api:local api
docker build -t ghcr.io/luisbarcelor/vire-web:local web
DOMAIN=localhost IMAGE_TAG=local POSTGRES_PASSWORD=local SIGNUP_ENABLED=true RESEND_API_KEY=local EMAIL_FROM=hello@vire.example.com docker compose -f compose.prod.yml up -d
```

Open https://localhost. The browser shows a warning because Caddy signs the local certificate itself. Sign-up is closed unless `SIGNUP_ENABLED` is `true`, and sending emails needs a real Resend key. To stop it, run the last command with `down` instead of `up -d`.

### Releasing a version

On every push to `main` that passes the checks, CI publishes both images to GitHub's container registry, tagged with the commit hash. This doesn't change the live app. To put a version live:

1. Wait for CI to pass on `main`.
2. Publish a GitHub release with a new tag such as `v0.1.0`, on the website or with `gh release create v0.1.0 --target main --generate-notes`. Add the "To check live" lines of its pull requests to the notes.
3. Follow the **Release** workflow in GitHub Actions. It passes once that version is live and responds.
4. Try the live checks from the notes. If one fails, open an issue.

The workflow only accepts commits whose checks passed on `main`, and it reuses the images CI built for them. If CI was still running, re-run the failed job when it finishes.

To put an earlier version live again, run the **Release** workflow by hand and choose that version's tag. This doesn't undo database changes.

## Author

Built by [Luis Barceló](https://github.com/luisbarcelor).

© 2026 Luis Barceló. All rights reserved. The code is public for viewing; it is not licensed for reuse.
