# App map

This is a guide to the main runtime areas and where to start tracing behavior. It is intentionally selective; use the source files for exact implementation details.

## Runtime and routes

- [`src/index.jsx`](../src/index.jsx) creates the browser routes, lazy-loads study pages, and mounts the providers.
- [`src/App.jsx`](../src/App.jsx) renders the home page and links to Vocabulary, Parsing Practice, Verbs, and About.
- [`src/StudySidebar.jsx`](../src/StudySidebar.jsx) provides navigation among the three main study areas.
- [`src/ProtectedRoute.jsx`](../src/ProtectedRoute.jsx), [`src/AuthContext.jsx`](../src/AuthContext.jsx), and [`src/authConfig.js`](../src/authConfig.js) contain the optional authentication flow. `AUTH_ENABLED` is false (guest mode) unless `VITE_AUTH_ENABLED=true` is set for the frontend build. Study routes are open in both modes: `ProtectedRoute` only waits for the stored sign-in state to load and never redirects. When sign-in is on, the home page shows a "Sign in / Register" button that opens the form from [`src/Login.jsx`](../src/Login.jsx) in place; there is no `/login` route.
- [`src/api/config.js`](../src/api/config.js) sets the API base URL: `VITE_API_BASE_URL`, or `http://localhost:5092/api` in dev and same-origin `/api` in production builds.
- [`src/ads.js`](../src/ads.js) loads Google AdSense only when `VITE_ADSENSE_CLIENT` is set.

The route `/alphabet` is wired in `src/index.jsx`, but alphabet learning is hidden from the normal home and study navigation. See [Product purpose](product-purpose.md).

## Study areas

- **Parsing Practice:** [`src/ParsingPractice/Verse.jsx`](../src/ParsingPractice/Verse.jsx) owns the main verse experience. `PickVerse.jsx` provides verse selection, `Word.jsx` handles word interactions, and the part-of-speech grid components provide focused parsing choices.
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

- [`src/greek_text/`](../src/greek_text/) contains the Greek New Testament text, lexicon and parsed word usages, vocabulary lists, and grammatical reference data.
- [`src/ParsingPractice/PickVerse.jsx`](../src/ParsingPractice/PickVerse.jsx) defines the book and chapter/verse selection metadata used by parsing practice.
- [`SR-usfm/`](../../SR-usfm/) contains source USFM text at the repository level. [`src/greek_text/greekText.js`](../src/greek_text/greekText.js) is the frontend text data entry point; check the generation or transformation path before editing either representation.

## Backend and persistence

- [`backend/LearnGreekAPI/Program.cs`](../backend/LearnGreekAPI/Program.cs) configures the .NET API: PostgreSQL through EF Core, JWT authentication, CORS origins from configuration, rate limiting on the auth endpoints, `GET /api/health`, and the `--migrate` command.
- `backend/LearnGreekAPI/Controllers/` contains auth and verse-score endpoints; `Models/` defines API and database shapes; `Services/UserService.cs` stores users in PostgreSQL and hashes passwords with ASP.NET Core `PasswordHasher` (old SHA-256 hashes are upgraded at the next login). The [backend README](../backend/README.md) lists the endpoints and settings.
- **Current release:** production (<https://www.didakey.net>, Netlify, frontend only) runs in guest mode. Vocabulary progress, resume location, verb preferences, and guest verse high scores are stored in browser local storage. The staging site (<https://didakey.droplet.smdhub.ws>) runs the full stack with sign-in on; there, a signed-in learner's verse high scores are saved to their account, while vocabulary progress, resume location and verb preferences stay in the browser. See [Deploying](deploy.md).
- **Longer-term goal:** progress that follows the learner's account across every frontend, sign-in on production, and learner profiles. Treat this as future product direction; do not describe it as currently available. The work is tracked in the [master plan](../../PLAN.md#a-accounts-and-learner-progress).

Relevant code: [`src/authConfig.js`](../src/authConfig.js), [`src/AuthContext.jsx`](../src/AuthContext.jsx), [`src/guestProgress.js`](../src/guestProgress.js), [`src/api/verseScoreApi.js`](../src/api/verseScoreApi.js), and [`backend/LearnGreekAPI/Program.cs`](../backend/LearnGreekAPI/Program.cs).

For local setup, use the [project README](../README.md), the [backend README](../backend/README.md) and the [authentication setup guide](../SETUP_GUIDE.md). Check the code when details matter.
