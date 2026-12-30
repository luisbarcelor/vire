# Vire

Mobile-first personal finance web app. This repo is public: never commit secrets, real financial data or private product notes.

## Layout

- `api/Vire.Api`: ASP.NET Core API on .NET 11. All routes start with `/api`.
- `api/Vire.Api.Tests`: xUnit tests that call the API through `WebApplicationFactory`, with a real PostgreSQL and Mailpit from Testcontainers. `ApiFixture` is shared, so each test creates its own accounts.
- `web`: React, TypeScript and Vite. Tests use Vitest and Testing Library.
- `docker-compose.yml`: PostgreSQL and Mailpit for local development only. Mailpit keeps every email instead of delivering it; read them at http://localhost:8025.
- `compose.prod.yml`: the production setup. Settings come from `.env`; see `.env.example`.
- `api/Dockerfile` and `web/Dockerfile`: the production images. The web image is Caddy with `web/Caddyfile` and the built React files.
- `.github/workflows/ci.yml`: the checks that run on every push to `main` and every pull request. On `main` it then publishes both images to GHCR, tagged by commit.
- `.github/workflows/release.yml`: puts a version live when its GitHub release is published, or when run by hand on an earlier version's tag. It reuses the images from `ci.yml`.
- `deploy/vire-deploy`: the script the release runs on the server. It uses the `compose.prod.yml` of that version. The server's copy of the script is installed by hand, and so are changes to the server's `.env`.

The web dev server sends `/api` calls to `http://localhost:5043`, so the web code uses relative URLs. In production Caddy does the same, and the API's port must stay unpublished because the API trusts forwarded headers from any sender.

Send emails through `IEmailSender`. The same SMTP code runs everywhere and only the `Email` settings change: Mailpit locally, Resend in production. `send-test-email` also works inside the production `api` container.

Data access uses Entity Framework Core and accounts use ASP.NET Core Identity. Map new endpoints on the `/api` group in `Program.cs`: its filter rejects cross-site requests, which the framework doesn't do for JSON.

## Commands

From the project root:

```bash
docker compose up -d                   # database and mail server
(cd api && dotnet tool restore && dotnet ef database update --project Vire.Api)
dotnet run --project api/Vire.Api      # API on :5043
dotnet run --project api/Vire.Api -- send-test-email me@example.com
dotnet test --solution api/Vire.slnx    # API tests
dotnet test --solution api/Vire.slnx --filter-class "*.HealthTests"
```

After changing the data model, from `api`, then review the generated file:

```bash
dotnet ef migrations add <Name> --project Vire.Api --output-dir Data/Migrations
```

In production the `migrate` service applies migrations before the API starts.

Production setup, locally at https://localhost:

```bash
docker build -t ghcr.io/luisbarcelor/vire-api:local api
docker build -t ghcr.io/luisbarcelor/vire-web:local web
DOMAIN=localhost IMAGE_TAG=local POSTGRES_PASSWORD=local SIGNUP_ENABLED=true RESEND_API_KEY=local EMAIL_FROM=hello@vire.example.com docker compose -f compose.prod.yml up -d
```

From `web`:

```bash
npm run dev      # web on :5173
npm run lint
npm run build    # also checks types
npm test
npx vitest run src/App.test.tsx
```

Before committing, run the checks for the part you changed. CI runs the API tests and the web lint, build and tests.

## Working on issues

- Work is tracked in GitHub Issues. `VIRE-N` is issue `#N`.
- Read the issue first. Its acceptance criteria define what is done, and "Not in scope" is a real limit.
- Tick a criterion only after checking it in the running app, locally or with the production setup. Close the issue once it is merged and every criterion is ticked, without waiting for a release.
- Write criteria that can be checked before a release. Only work on production itself, such as domains, deployments or email delivery, has criteria that need the live app.
- What can't be tested before a release goes in the pull request's "To check live" line, and from there to the notes of the GitHub release. If something fails live, open a new issue.
- Dependencies are written in the issue and also set as GitHub "blocked by" links. Keep both in step.
- New issues follow `.github/ISSUE_TEMPLATE/deliverable.md`.
- An issue too big for one reviewable pull request becomes an epic with sub-issues. Work on the sub-issues, and tick the epic's criterion when its sub-issue is done.
- One sub-issue is one pull request. If it grows past about 15 files, not counting generated ones, split it.

## Conventions

- Code, issues, commits and docs are in English.
- Commit messages start with a type: `feat:`, `fix:`, `docs:`, `chore:`, `ci:` or `test:`.
- Pull requests follow `.github/pull_request_template.md`. Delete the optional sections that don't apply.
- Money calculations need automated tests.
- A migration must keep working with the previous version's code, because going back a version doesn't undo it. Removing or renaming a column takes two releases.
- Every endpoint that returns user data needs a test showing that another account can't read or change it.
- Update the README when setup, stack or project status changes.
