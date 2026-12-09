# DidaKey master plan

The single place that tracks where DidaKey is going and what is and isn't done.

**Last updated:** 2026-12-09

## How this plan works

1. **Everything goes through the plan.** Every new idea or feature gets an entry here before work starts on it. If it isn't in the plan, add it first.
2. **Reference the plan ID** (for example `C2`) in the pull request that does the work, and update the item's status in that same pull request.
3. **Keep entries short.** An entry says what the item is, its status, and what it depends on. Longer reasoning lives in [`learn-koine/docs/future/`](learn-koine/docs/future/README.md): agreed direction in `directions.md`, unagreed proposals in `ideas.md`.
4. **Don't fill open decisions by assumption.** List them under the workstream and settle them before the work that depends on them.

### Status key

| Mark | Meaning |
| --- | --- |
| ✅ | Done |
| 🚧 | In progress |
| 📋 | Planned: agreed, not started |
| 💡 | Idea: not agreed yet |
| ⏸️ | On hold |

## Where we are

- **Staging:** <https://didakey.droplet.smdhub.ws>, full stack with sign-in on. Every merge to `master` deploys there ([how](learn-koine/docs/deploy.md)).
- **Production:** <https://www.didakey.net> on Netlify, frontend only, guest mode.
- **Now:** project foundation is finished. No feature workstream has started.
- **Next up:** [C. Greek content in the database](#c-greek-content-in-the-database), which the native apps and MCP access both depend on.
- **Big future goal:** [M. MCP access](#m-mcp-access-for-learners-ai-agents), so students can study through their own AI agents.

## Workstreams

### F. Foundation

Getting the project ready for ongoing development.

| ID | Item | Status | Notes |
| --- | --- | --- | --- |
| F1 | Move the repository to Salt Marsh Digital and clean it up | ✅ | PR #1 |
| F2 | Lint, frontend tests, backend tests | ✅ | PR #1. ESLint, Vitest, xUnit |
| F3 | CI on pull requests | ✅ | PR #1 |
| F4 | Make the app deployable (config from environment, salted password hashing, health check, migrations) | ✅ | PR #2 |
| F5 | Automatic deploy to the staging site | ✅ | PR #3 |
| F6 | Branch protection on `master` | ✅ | Pull request and passing CI required |
| F7 | This master plan | ✅ | |
| F8 | Clear the 38 lint warnings in existing code | ✅ | PR #5. Lint now fails on any warning |
| F9 | Unique usernames enforced by the database | ✅ | PR #7. Unique ignoring case and surrounding spaces |
| F10 | Bring older docs in line with the code | ✅ | PR #8 |
| F11 | Choose a license for the repository | 📋 | None today, and the repository is public |
| F12 | Verified TLS certificate for the database connection | 📋 | Staging trusts a self-signed certificate |
| F13 | Bug: conjunctions score 0 points in `scoreVerse` | ✅ | PR #11. Misspelled key fixed and tested. No learner-visible change: nothing in the app calls `scoreVerse` (see I3) |
| F14 | Bug: `verseSlice.getRandomVerse` can pick a book or chapter that does not exist | 📋 | Goes away when C4 replaces it with the API. Found during C1 |

### C. Greek content in the database

Move the Greek text, lexicon and vocabulary out of the frontend bundle and into PostgreSQL, served by the API. Today about 6 MB of content ships inside the JavaScript bundle (`learn-koine/src/greek_text/`), and fixing a definition or a spelling needs a code release. Background: [Product direction](learn-koine/docs/future/directions.md#move-learning-content-to-data-storage).

| ID | Item | Status | Notes |
| --- | --- | --- | --- |
| C1 | Design the content schema (books, verses, words and their parsing, lexicon entries, vocabulary lists, grammar reference data) and the read API shape | ✅ | [Design document](learn-koine/docs/design/content-schema.md), PR #9. Decisions recorded below |
| C2 | Seed command that fills an empty database from the source files (`SR-usfm/`, lexicon, grammar data), used for first load, local development and CI | ✅ | PRs #12 (tables), #13 (seed inputs in [`content-seed/`](content-seed/README.md)), #15 (`--seed-content` command). Staging still has to be seeded once by hand: see [deploy guide](learn-koine/docs/deploy.md#seeding-content) |
| C3 | Read API for verses, word parsing, lexicon and vocabulary | 🚧 | [Implementation design](learn-koine/docs/design/content-api.md), PR #14. C3.1 (foundation, `content/version`, `books`) ✅ PR #16. C3.2 (verses) and C3.3 (word lists) ✅ PR #17, which unblocks C4. Built in slices C3.1 to C3.6 for the website (C3.1 to C3.3 unblock C4), then C3.7 to C3.10 for native apps and MCP |
| C4 | Parsing Practice reads from the API | ✅ | PR #18. Must not reach production until production has an API (R). The grids still read `legacyParse`; moving them to the structured fields is a follow-up before C7 |
| C5 | Vocabulary reads from the API | 📋 | Needs C3 |
| C6 | Verb Practice reads from the API | 📋 | Needs C3 |
| C7 | Remove the bundled data files and confirm the smaller bundle | 📋 | Needs C4 to C6 and C9 |
| C8 | A way to correct content without a code release, with edit history that keeps the original value | 📋 | Who may edit, and review before publishing, not decided |
| C9 | Grammar reference data (articles, pronouns, prepositions, conjunctions, adverbs, paradigms) served from the API and used by the practice grids | 📋 | Needs C3 |
| C10 | Content versioning so clients can cache and know when to refresh | 📋 | Part of the C3 API design |

**Decisions (2026-12-09)**

- **Guest mode stays, and guests get content from the API.** Guest means "no account", not "no server". Content endpoints are public and read-only. There is no bundled fallback. Production therefore needs the API before this workstream ships there (R1).
- **The database is the source of truth.** The source files seed it and stay in the repository as the record of where the text came from. Corrections are made in the database and keep an edit history, so the original value is never lost.
- **All content moves now, grammar reference data included:** verses, word parsing, lexicon, vocabulary lists, and the articles, pronouns, prepositions, conjunctions, adverbs and paradigms.
- **The text is seeded from the newer edition in `SR-usfm/`** (decided after the design). It changes 213 words in 201 verses compared with what the site shows today; verse references and saved scores are unaffected.
- **Answers are graded against each word's parsing in its verse** for nouns, adjectives, pronouns and verbs (decided after the design). Articles stay lenient: any case the form can have is accepted.
- **The vocative marker is a clickable case choice** in the Parsing Practice grids, so a word that is vocative in its verse can be scored (decided with the API design, built in C4).
- **No offline requirement for the website.** Responses carry a content version so clients can cache and refresh. That leaves room for offline study in the native apps (N) without redesigning the API.

**Open decisions**

- Who may correct content, and whether a correction is reviewed before learners see it (C8).
- Confirm the license and required attribution of the glosses (the README credits the OpenGNT lexicons) before the content API is public. Does not block building it.

### N. Native iOS and Android apps

DidaKey as installable apps on the App Store and Google Play.

| ID | Item | Status | Notes |
| --- | --- | --- | --- |
| N1 | Choose the approach | 📋 | See open decisions |
| N2 | App shell with the three study areas | 📋 | Needs N1, and C3 for content |
| N3 | Sign-in and synced progress in the apps | 📋 | Needs A2 |
| N4 | Store accounts, listings, icons and screenshots | 📋 | |
| N5 | Build and release pipeline (TestFlight, Play internal testing) | 📋 | Needs N2 |
| N6 | Public store release | 📋 | Needs N3 to N5 |

**Open decisions**

- Approach: wrap the existing React app (Capacitor), rebuild the screens in React Native, or write fully native apps. This trades speed and code sharing against native feel.
- Offline study: required at launch or not. Depends on the caching decision in C.
- Guest mode in the apps, or sign-in required.
- Whether the apps carry ads.

### A. Accounts and learner progress

Progress that follows the learner everywhere. **Requirement:** an account holds the same state no matter which frontend is used to reach it: the website, the iOS and Android apps (N), or a learner's AI agent through MCP (M). Progress and settings that matter to the learner live in the account, behind the API, never only in one client. Background: [Product direction](learn-koine/docs/future/directions.md#account-based-learning-progress).

| ID | Item | Status | Notes |
| --- | --- | --- | --- |
| A1 | Sign-in, registration and saved verse scores | ✅ | Live on staging. Not on production |
| A2 | Sync all learner progress to the account: vocabulary progress, resume location and verb settings | 📋 | Stored only in the browser today. Blocks N3 and M4 |
| A3 | Password reset | 📋 | Needs an email address on the account and a way to send mail |
| A4 | Longer-lived sessions (refresh tokens, "remember me") | 📋 | Sign-in expires after 24 hours |
| A5 | Learner profile | 💡 | Fields not decided |
| A6 | Which settings belong to the account, the device, or the whole app | 💡 | [Open question](learn-koine/docs/future/directions.md#settings-as-data) |
| A7 | Passkey sign-in | 📋 | Works on the web and in the native apps |
| A8 | Password strength rules | 💡 | Today the only rule is at least 8 characters. From the old setup-guide checklist |
| A9 | Email address on the account, with verification | 💡 | Needed by A3. From the old setup-guide checklist |

**Open decisions**

- Passkeys alongside passwords, or replacing them for new accounts.
- Account recovery when a learner loses their passkey device (ties to A3).
- What happens to progress made as a guest when the learner signs in on that device.

### M. MCP access for learners' AI agents

**The big future goal.** Offer DidaKey through the Model Context Protocol so students can connect their own AI harness and work with the system from there: quizzes, tests, study work and their own progress. Background: [Product direction](learn-koine/docs/future/directions.md#mcp-access-for-learners-ai-agents).

| ID | Item | Status | Notes |
| --- | --- | --- | --- |
| M1 | Define the tools an agent gets (quizzes, tests, study work, looking up content, reading and recording progress) | 📋 | |
| M2 | Learner authorizes an agent to act on their account, and can revoke it | 📋 | Needs a standard authorization flow on the API |
| M3 | MCP server exposing content and study tools | 📋 | Needs C3 and M1 |
| M4 | Agent activity counts toward the learner's progress | 📋 | Needs A2 and M2 |
| M5 | Setup guide for students, and listings in agent directories | 📋 | Needs M3 |

**Open decisions**

- Read-only at first (content and quizzes), or recording progress from day one.
- How answers are checked: by DidaKey, so an agent cannot simply mark its own work correct.
- Limits on use, and whether MCP access is free or part of a paid tier.
- Which agent platforms to test against first.

### R. Production release

Taking what is on staging to real users.

| ID | Item | Status | Notes |
| --- | --- | --- | --- |
| R1 | Decide where production runs once it needs the API | 📋 | Netlify serves only the frontend today. Must be settled before workstream C reaches production |
| R2 | Production database with backups | 📋 | Needs R1 |
| R3 | Point `didakey.net` at the full stack and turn accounts on | 📋 | Needs R1, R2 and A3 |
| R4 | Keep ads working on production | 📋 | Netlify must set `VITE_ADSENSE_CLIENT` |

### I. Ideas

Not agreed. Details in [Ideas and open questions](learn-koine/docs/future/ideas.md).

| ID | Item | Status | Notes |
| --- | --- | --- | --- |
| I1 | Official alphabet learning | 💡 | A hidden Phaser game exists at `/alphabet` |
| I3 | Show a maximum score per verse in Parsing Practice | 💡 | `scoreVerse` computes one but nothing uses it, and its points differ from what the grids award. Decide: wire it up consistently, or delete it. Open sub-questions: participles and infinitives count twice; several pronoun kinds and interjections score nothing |
| I2 | Tools for learners' own AI agents | ✅ agreed | Promoted to workstream M on 2026-12-09 |

## Adding to the plan

- **A new idea:** add a row under [Ideas](#i-ideas) with the next free `I` number, and a short write-up in `learn-koine/docs/future/ideas.md` if it needs more than a line.
- **An idea that gets agreed:** move it into a workstream (or start a new one with its own letter), give it that workstream's next number, and mark it 📋.
- **Starting work:** mark the item 🚧. **Finishing:** mark it ✅ and note the pull request.
- **IDs are permanent.** Don't renumber or reuse them; a dropped item stays in the table marked as dropped, with the reason.
