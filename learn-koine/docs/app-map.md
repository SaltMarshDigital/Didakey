# App map

This is a guide to the main runtime areas and where to start tracing behavior. It is intentionally selective; use the source files for exact implementation details.

## Runtime and routes

- [`src/index.jsx`](../src/index.jsx) creates the browser routes, lazy-loads study pages, and mounts the providers.
- [`src/App.jsx`](../src/App.jsx) renders the home page and links to Vocabulary, Parsing Practice, Verbs, and About.
- [`src/StudySidebar.jsx`](../src/StudySidebar.jsx) provides navigation among the three main study areas.
- [`src/ProtectedRoute.jsx`](../src/ProtectedRoute.jsx), [`src/AuthContext.jsx`](../src/AuthContext.jsx), and [`src/authConfig.js`](../src/authConfig.js) contain the optional authentication flow. `AUTH_ENABLED` is false (guest mode) unless `VITE_AUTH_ENABLED=true` is set for the frontend build. Study routes are open in both modes: `ProtectedRoute` only waits for the stored sign-in state to load and never redirects. When sign-in is on, the home page shows a "Sign in / Register" button that opens the form from [`src/Login.jsx`](../src/Login.jsx) in place; there is no `/login` route.
- [`src/api/config.js`](../src/api/config.js) sets the API base URL: `VITE_API_BASE_URL`, or `http://localhost:5092/api` in dev and same-origin `/api` in production builds.
- [`src/api/contentApi.js`](../src/api/contentApi.js) is the client for the public content API under `/api/v1` ([design](design/content-api.md), section 12): one `request` helper, `ContentApiError` with the API's problem `type`, memoised books and word lists, verse and random-verse calls with abort support. It keeps no copies of content in browser storage; the HTTP cache does the caching.
- [`src/ads.js`](../src/ads.js) loads Google AdSense only when `VITE_ADSENSE_CLIENT` is set.

The route `/alphabet` is wired in `src/index.jsx`, but alphabet learning is hidden from the normal home and study navigation. See [Product purpose](product-purpose.md).

## Study areas

- **Parsing Practice:** [`src/ParsingPractice/Verse.jsx`](../src/ParsingPractice/Verse.jsx) owns the main verse experience. It reads everything from the content API (plan item C4; no bundled text or lexicon): `useVerseLoader.js` loads a verse by reference (from the address bar, the menus, prev/next) or at random, keeps one request in flight, prefetches the next or another random verse, and holds the loading and error state that `VerseStatus.jsx` shows. `PickVerse.jsx` builds the book, chapter and verse menus from `GET /api/v1/books` (omitted verses such as Matthew 17:21 are not offered) and moves with the verse's `previousRef`/`nextRef`. `Word.jsx` shows each API word (`prefix + text + suffix`) and hands the grids `toLegacyWord(apiWord)` from `legacyWord.js`, so they keep grading on `legacyParse`; the checks themselves are the pure functions in `gradeAnswers.js`. Articles stay lenient through their `legacyParse`; the preposition and conjunction quizzes compare with the word's `quizGloss` and draw distractors from the word lists (`useWordListGlosses.js`). A word that is vocative in context is scored by clicking the vocative marker.
- **Vocabulary:** [`src/Vocabulary/Vocabulary.jsx`](../src/Vocabulary/Vocabulary.jsx) is the main page. `VocabularyCategory.js` defines category groupings (frequency and by books), while `MenuVocabulary.jsx` and the shared vocabulary data support study selection and cards.
- **Verb Practice:** [`src/Verbs/Verb.jsx`](../src/Verbs/Verb.jsx) coordinates the verb study page; `VerbGrid.jsx` presents form choices and `VerbMenuOptions.jsx` exposes study options (what kind of verbs to study).
- **About:** [`src/About/About.jsx`](../src/About/About.jsx) describes the app to learners and contains content attribution.

Focused flow guides belong under `docs/pages/` as those guides are written.

## Shared state and behavior

- [`src/store.js`](../src/store.js) combines Redux slices for verse, word, count, parsing, verb, and score state.
- [`src/features/`](../src/features/) contains those state slices and related helpers. A page dispatches actions and reads selectors to coordinate its current study session.
- [`src/utils.js`](../src/utils.js) contains shared parsing and scoring helpers, including high-score reads and writes.
- [`src/guestProgress.js`](../src/guestProgress.js) stores guest resume location, vocabulary progress, and verb preferences in browser local storage.
- [`src/api/verseScoreApi.js`](../src/api/verseScoreApi.js) handles score API calls for a signed-in user when sign-in is on; guest high scores are stored locally by `utils.js`.

In guest mode, and for visitors who have not signed in, progress and high scores are saved in browser local storage.

## Learning content

- **Parsing Practice** gets its Greek text, parsings, glosses, books and word lists from the content API (`/api/v1`), which the backend serves from PostgreSQL after `--seed-content` (see the [backend README](../backend/README.md#seeding-greek-content)). There is no bundled fallback: without the API the page shows "Couldn't load this verse", and before the database is seeded (`503 content-unavailable`) it says the Greek text is not available yet. **So a build with this Parsing Practice must not go to production (frontend-only hosting on Netlify) until production has the API.**
- [`src/greek_text/`](../src/greek_text/) still contains the bundled Greek New Testament text, lexicon and parsed word usages, vocabulary lists, and grammatical reference data. Vocabulary and Verb Practice still read them (plan items C5, C6 move them to the API); they are deleted in C7. Parsing Practice no longer imports them.
- [`SR-usfm/`](../../SR-usfm/) contains source USFM text at the repository level; the content seed reads it. [`src/greek_text/greekText.js`](../src/greek_text/greekText.js) is the old bundled copy of the text; check the generation or transformation path before editing either representation.

## Backend and persistence

- [`backend/LearnGreekAPI/Program.cs`](../backend/LearnGreekAPI/Program.cs) configures the .NET API: PostgreSQL through EF Core, JWT authentication, CORS origins from configuration, rate limiting on the auth endpoints, `GET /api/health`, and the `--migrate` command.
- `backend/LearnGreekAPI/Controllers/` contains auth and verse-score endpoints; `Models/` defines API and database shapes; `Services/UserService.cs` stores users in PostgreSQL and hashes passwords with ASP.NET Core `PasswordHasher` (old SHA-256 hashes are upgraded at the next login). The [backend README](../backend/README.md) lists the endpoints and settings.
- **Current release:** production (<https://www.didakey.net>, Netlify, frontend only) runs in guest mode. Vocabulary progress, resume location, verb preferences, and guest verse high scores are stored in browser local storage. The staging site (<https://didakey.droplet.smdhub.ws>) runs the full stack with sign-in on; there, a signed-in learner's verse high scores are saved to their account, while vocabulary progress, resume location and verb preferences stay in the browser. See [Deploying](deploy.md).
- **Longer-term goal:** progress that follows the learner's account across every frontend, sign-in on production, and learner profiles. Treat this as future product direction; do not describe it as currently available. The work is tracked in the [master plan](../../PLAN.md#a-accounts-and-learner-progress).

Relevant code: [`src/authConfig.js`](../src/authConfig.js), [`src/AuthContext.jsx`](../src/AuthContext.jsx), [`src/guestProgress.js`](../src/guestProgress.js), [`src/api/verseScoreApi.js`](../src/api/verseScoreApi.js), and [`backend/LearnGreekAPI/Program.cs`](../backend/LearnGreekAPI/Program.cs).

For local setup, use the [project README](../README.md), the [backend README](../backend/README.md) and the [authentication setup guide](../SETUP_GUIDE.md). Check the code when details matter.
