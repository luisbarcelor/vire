# Vire

**Understand your money, save more and decide with peace of mind.**

Vire is a personal finance app for people and families, designed for your phone first.

> **Status:** early development. The project structure is in place, but no features are built yet and there is no demo.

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
- **Hosting:** Docker Compose on a small Arm server, with Caddy for HTTPS

## Running it locally

You need the .NET 11 SDK, Node.js 26 and Docker with Compose. Run each part in its own terminal, from the project root:

```bash
# Database (the API doesn't use it yet)
docker compose up -d

# API, at http://localhost:5043
dotnet run --project api/Vire.Api

# Web, at http://localhost:5173
cd web
npm install
npm run dev
```

Run the tests with `dotnet test --solution api/Vire.slnx` and, from `web`, `npm test`.

### Production setup

In production, Caddy serves the web app over HTTPS and sends `/api` calls to the API. To try it locally, with ports 80 and 443 free:

```bash
docker build -t ghcr.io/luisbarcelor/vire-api:local api
docker build -t ghcr.io/luisbarcelor/vire-web:local web
DOMAIN=localhost IMAGE_TAG=local docker compose -f compose.prod.yml up -d
```

Open https://localhost. The browser shows a warning because Caddy signs the local certificate itself. To stop it, run the last command with `down` instead of `up -d`.

On every push to `main` that passes the checks, CI publishes both images to GitHub's container registry, tagged with the commit hash.

## Author

Built by [Luis Barceló](https://github.com/luisbarcelor).

© 2026 Luis Barceló. All rights reserved. The code is public for viewing; it is not licensed for reuse.
