# Working in this repository

- **The master plan is [`PLAN.md`](PLAN.md).** Read it before starting work. Every new idea or feature must have an entry there before work starts; add one if it is missing. Reference the plan ID in the pull request and update the item's status in the same pull request.
- App code and docs live in [`learn-koine/`](learn-koine/README.md); code guides are in [`learn-koine/docs/`](learn-koine/docs/README.md).
- `master` is protected and deploys to staging on merge. Work on a branch and open a pull request; CI must pass.
- Before opening a pull request, run in `learn-koine/`: `npm run lint`, `npm test`, `npm run build`, and `dotnet test learn-koine.sln` (needs PostgreSQL 16; see `learn-koine/backend/README.md`).
