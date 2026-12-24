# Vire

Mobile-first personal finance web app. This repo is public: never commit secrets, real financial data or private product notes.

## Layout

- `api/Vire.Api`: ASP.NET Core API on .NET 11. All routes start with `/api`.
- `api/Vire.Api.Tests`: xUnit tests that call the API through `WebApplicationFactory`.
- `web`: React, TypeScript and Vite. Tests use Vitest and Testing Library.
- `docker-compose.yml`: PostgreSQL for local development only.
- `.github/workflows/ci.yml`: the checks that run on every push to `main` and every pull request.

The web dev server sends `/api` calls to `http://localhost:5043`, so the web code uses relative URLs.

Chosen but not added yet: Entity Framework Core for data access and ASP.NET Core Identity for accounts.

## Commands

From the project root:

```bash
docker compose up -d                 # database
dotnet run --project api/Vire.Api    # API on :5043
dotnet test api/Vire.slnx            # API tests
dotnet test api/Vire.slnx --filter HealthTests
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
- Tick a criterion only after checking it in the running app.
- Dependencies are written in the issue and also set as GitHub "blocked by" links. Keep both in step.
- New issues follow `.github/ISSUE_TEMPLATE/deliverable.md`.

## Conventions

- Code, issues, commits and docs are in English.
- Commit messages start with a type: `feat:`, `fix:`, `docs:`, `chore:`, `ci:` or `test:`.
- Money calculations need automated tests.
- Every endpoint that returns user data needs a test showing that another account can't read or change it.
- Update the README when setup, stack or project status changes.
