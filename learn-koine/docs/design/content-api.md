# Content read API: implementation design (plan item C3)

Status: design, for review. Builds on [`content-schema.md`](content-schema.md) (C1), whose section 5 is the starting contract. Plan items that use it: C4 (Parsing Practice), C5 (Vocabulary), C6 (Verb Practice), C9 (grammar), and later N (native apps) and M3 (MCP server).

This document makes section 5 buildable: it splits C3 into slices that one session can build and one pull request can review, fixes the contract of every endpoint the website needs, and says where the code goes, how queries are shaped, how caching works, and how it is tested. Where it changes section 5 it says so (section 1.2). Facts about current code come from reading `learn-koine/src/` and the C2 branch `claude/c2-content-tables-86e4da` (entities in `Models/Data/Content/`, `Content/GreekText.cs`, `Content/ContentVocabulary.cs`); facts about the data come from scripts run over `SR-usfm/` and `src/greek_text/`.

Owner decisions this design takes as fixed (PLAN.md, workstream C): guests read content from public endpoints with no bundled fallback; the text comes from `SR-usfm/`; answers are graded against each word's in-context parsing for nouns, adjectives, pronouns and verbs, while articles stay lenient (any case, number and gender the form can have).

## Contents

1. [Summary](#1-summary)
2. [Slices](#2-slices)
3. [Rules shared by every endpoint](#3-rules-shared-by-every-endpoint)
4. [Endpoint contracts for the website slices](#4-endpoint-contracts-for-the-website-slices)
5. [`legacyParse`, articles, quiz glosses, randomness, references](#5-legacyparse-articles-quiz-glosses-randomness-references)
6. [Endpoints for native apps and MCP (later slices)](#6-endpoints-for-native-apps-and-mcp-later-slices)
7. [Code structure](#7-code-structure)
8. [Query design](#8-query-design)
9. [Versioning and caching as code](#9-versioning-and-caching-as-code)
10. [Cross-cutting concerns](#10-cross-cutting-concerns)
11. [Testing](#11-testing)
12. [Frontend client outline (C4 to C6)](#12-frontend-client-outline-c4-to-c6)
13. [Open questions for the owner](#13-open-questions-for-the-owner)
14. [Noticed in passing](#14-noticed-in-passing)

---

## 1. Summary

### 1.1 Decisions at a glance

| Topic | Decision |
| --- | --- |
| Style | MVC controllers under `api/v1/...`, as the project already uses controllers. One query service per area, DTOs as records, projection straight to DTOs. |
| Slices | Six website slices (C3.1 to C3.6) in the order C4, C5, C6, C9 need them, then five later slices for native apps and MCP. |
| In-memory snapshot | One singleton holds the content versions, the 27 books with their chapters, and an index of all 7,914 verse references with word counts. It serves `/books`, reference validation, previous/next verse and random verse with no database query. Re-read every 30 seconds (one 4-row query) and on demand after an edit. |
| Caching | One action filter, `[ContentCache(areas)]`, does `ETag`, `If-None-Match` → 304 without touching the database, `Cache-Control` and the `?v=` immutable rule. Random endpoints opt out (`no-store`). |
| `legacyParse` | `Code + "｜" + description`, where the description is generated at read time from the in-context parsing columns by one C# function, in the grammar of section 5.2. Articles keep today's `JSON + " definite article"` string, built from the article word list, so the article grid stays lenient. |
| Articles | Each article word in a verse carries `acceptedParsing` (every case, number and gender the form can have), from the `articles` word list. |
| Preposition and conjunction quiz | Each such word in a verse carries `quizGloss` (the correct answer). Distractors come from the whole list, fetched once per session, with the existing client algorithm. |
| Random verse | Picked in memory from the verse index. Random forms: PostgreSQL `ORDER BY random()` over at most about 22,000 rows; weighted by frequency with `-ln(random()) / Frequency`. |
| Errors | `ProblemDetails` with stable `type` slugs (section 10.5). |
| Rate limit | Per-client token bucket, 600 requests a minute sustained, bursts of 120, keyed by the forwarded client address (IPv6 by /64). |
| CORS | Content endpoints allow any origin, `GET` only, no credentials. |
| Tests | Unit tests with no database; endpoint tests in a new `LearnGreekAPI.IntegrationTests` project against PostgreSQL 16 seeded once per run with the real C2 seed; a `legacyParse` contract test over every parsing in the database. |

### 1.2 Where this design changes or tightens section 5 of the schema design

| # | Section 5 said | This design | Why |
| --- | --- | --- | --- |
| 1 | `legacyParse` is exactly what `parseWord(...).parse` returns today. | It is generated from the word's in-context parsing in the legacy grammar (5.1 to 5.3), and is guaranteed to satisfy every substring check the frontend makes (5.4). | Grading in context (owner decision) means the string cannot equal the old per-spelling lookup. What must stay the same is how the grids react to it. |
| 2 | Grammar-list membership comes from the word lists, fetched once. | Each verse word also carries `quizGloss` (prepositions, conjunctions) and `acceptedParsing` (articles). Lists are still fetched once for distractors. | Matching a word to a list item needs `GreekText.MatchKey`, which exists only in C#. Doing it on the server avoids porting it to JavaScript. |
| 3 | `chapterVerseCounts` = `count(*)` per chapter. | `chapterLastVerses` (highest verse number) plus `missingVerses`. | 18 chapters of the SR edition omit verses (Matthew 17:21, John 8:1–11 …). A count of 26 for Matthew 17 would hide verse 27 from the verse menu. |
| 4 | Every content response has an `ETag`. | Random endpoints (`verses/random`, `forms/random`) send `Cache-Control: no-store` and no `ETag`. | A cached random answer is not random. |
| 5 | `ETag: W/"text-42"`, one area per response. | An endpoint may depend on several areas; the tag lists each, plus a shape revision: `W/"r1-text40-grammar12"`. `contentVersion` in the body is the highest of those area versions. | A verse response carries quiz glosses from the grammar area; a gloss fix there must invalidate cached verses. The shape revision makes a deploy that changes a response's fields invalidate old cached copies. |
| 6 | The in-memory version cache is refreshed when an edit commits. | Also re-read at most every 30 seconds. | The seed runs as a separate process (`--seed-content`), so the API cannot be told. |
| 7 | `?v=` gives an immutable response. | Kept, but the website does not use `?v=`; it relies on `ETag` revalidation. `?v=` is for native apps and bulk export. | An immutable year-long cache entry would outlive a deploy that adds a field the new website needs. |
| 8 | `verses/random`: uniform over verses, with `book`, `chapter`, `minWords`, `maxWords`. | Same, plus `exclude` (recently seen references); computed in memory, not in SQL. | Avoids repeats in a session; the verse index is already in memory. |
| 9 | Verse field `"verse": 1` inside the `verse` object. | Renamed `verseNumber`. | `verse.verse` is confusing; the column is `VerseNumber`. |
| 10 | `books/{book}/chapters/{chapter}` listed with the website endpoints. | Moved to a later slice (C3.7). | No website screen reads a whole chapter today. Its query is designed here (section 8) so it is ready. |
| 11 | `forms/random` returns `total`. | Also `remaining` and `excludeIgnored`; precise `voice`, `deponent` and `type` semantics; `partOfSpeech` defaults to `verb`. | Behaviour near exhaustion and the Verb Practice menu need exact rules (4.9). |
| 12 | `forms/facets`: counts per value. | Each dimension's counts ignore that dimension's own filter (standard faceted search), every allowed value is listed (zero included). | That is what a menu needs to grey out impossible choices. |
| 13 | Possessive pronouns: today's description includes the possessor's number (`Possessive pronoun, first, singular, nominative, plural, neuter`). | The generated description drops the possessor number (it stays in `Code`). | The pronoun grid tests `includes("singular")`, so today a plural possessive accepts "singular" as correct. |

---

## 2. Slices

Each slice is one session and one pull request, merged in this order. Slices C3.1 to C3.6 are exactly what the website needs; C3.7 onwards do not block the website.

| Slice | Endpoints | Needed by | Tables read | Depends on |
| --- | --- | --- | --- | --- |
| **C3.1 Foundation** | `GET /api/v1/content/version`, `GET /api/v1/books` | C4 | `ContentAreas`, `ContentReleases`, `Books`, `Verses` (index columns only) | C2 part 1 (tables) merged |
| **C3.2 Verses** | `GET /api/v1/verses/{ref}`, `GET /api/v1/verses/random` | C4 | `Verses`, `Tokens`, `WordForms`, `Lemmas`, `Parsings`, `WordListItems` | C3.1; C2 seed merged (tokens, parsings, word lists) |
| **C3.3 Word lists** | `GET /api/v1/grammar/word-lists`, `GET /api/v1/grammar/word-lists/{id}` | C4 | `WordLists`, `WordListItems`, `Parsings` | C3.1 (can be built in parallel with C3.2) |
| **C3.4 Vocabulary** | `GET /api/v1/vocabulary/decks`, `GET /api/v1/vocabulary/decks/{deckId}/entries` | C5 | `VocabularyDecks`, `VocabularyDeckEntries`, `VocabularyEntries` | C3.1 |
| **C3.5 Verb forms** | `GET /api/v1/forms/random`, `GET /api/v1/forms/facets` | C6 | `WordForms`, `Parsings`, `Lemmas` | C3.2 (reuses its parsing DTO and `LegacyParse`) |
| **C3.6 Paradigms** | `GET /api/v1/grammar/paradigms`, `GET /api/v1/grammar/paradigms/{id}` | C9 | `Paradigms`, `ParadigmCells` | C3.1 |
| C3.7 Reading and look-up *(not blocking the website)* | `GET /api/v1/books/{book}/chapters/{chapter}`, `GET /api/v1/forms?text=`, `GET /api/v1/forms/{formId}`, published OpenAPI document | N, M3 | as C3.2 | C3.2 |
| C3.8 Lexicon browse *(not blocking)* | `GET /api/v1/lemmas`, `GET /api/v1/lemmas/{id}`, `GET /api/v1/vocabulary/entries` | N, M3 | `Lemmas`, `WordForms`, `Tokens`, `VocabularyEntries` | C3.7 |
| C3.9 Word search *(not blocking)* | `GET /api/v1/tokens` | M3 | `Tokens` and joins | C3.7 |
| C3.10 Bulk export *(not blocking; build when N needs offline study)* | `GET /api/v1/content/export/{area}` | N | all content tables | C3.8 |

C4 can start when C3.1 to C3.3 are merged, C5 after C3.4, C6 after C3.5, C9 after C3.6.

### C3.1 Foundation

Builds everything the other slices copy, with the two simplest endpoints.

- `ContentSnapshotStore` (section 9.2), `[ContentCache]` filter (9.3), `ContentControllerBase` (7.2), `ContentProblems` and the `/api/v1` fallback (10.5), the `content` rate-limit policy (10.2), the `PublicContent` CORS policy (10.3), response compression for `/api/v1` (10.1), the JSON encoder setting (10.7), `VerseReference` and book aliases (5.7, unit-tested here because the alias table lives in the snapshot), `public partial class Program` for tests.
- Endpoint tests in `LearnGreekAPI.IntegrationTests` (11.2). *As built:* the project, its PostgreSQL fixture on the real C2 seed and the CI change of 11.4 already came with C2, so C3.1 only adds `ContentApiFactory`/`ContentApiFixture` and the tests.

Acceptance:

- [ ] `GET /api/v1/books` returns 27 books in canonical order with `chapterLastVerses` and `missingVerses` (Matthew 17: last verse 27, missing `[21]`) and makes no database query (asserted with an EF command interceptor counting commands).
- [ ] Second request with `If-None-Match` set to the returned `ETag` gets `304`, no body, and the same `ETag` and `Cache-Control`; no database query.
- [ ] `?v=<current>` gives `Cache-Control: public, max-age=31536000, immutable`; an older or newer `v` gives the default; a non-integer `v` gives 400 `invalid-parameter`.
- [ ] Before any seed (empty `ContentReleases`), content endpoints return 503 `content-unavailable`; `/api/health` is unchanged.
- [ ] Unknown path under `/api/v1/` returns 404 `not-found` as `application/problem+json`; existing `/api/Auth` and `/api/VerseScores` behave exactly as before (existing tests pass).
- [ ] Exceeding the limit returns 429 `rate-limited` with `Retry-After`; the auth policy is unchanged.
- [ ] A cross-origin `GET` gets `Access-Control-Allow-Origin: *` and `Access-Control-Expose-Headers: ETag, Retry-After`; `/api/Auth` still uses the `AllowFrontend` policy.
- [ ] Responses are Brotli- or gzip-compressed when asked; Greek text appears unescaped in JSON.
- [ ] A test enumerates all endpoints under `api/v1` and asserts each has the `content` rate-limit policy, the `PublicContent` CORS policy and `AllowAnonymous`.
- [ ] Unit tests for `VerseReference` (every case in 5.7) and alias uniqueness across the 27 books.

#### C3.1 as built: patterns to copy and divergences

**Adding an endpoint (C3.2 onwards).**

1. Controller in `Controllers/Content/`, `sealed`, deriving from `ContentControllerBase`, `[Route("api/v1/…")]`. Copy `BooksController.cs` (snapshot only) or the `VersesController` sketch in 7.2 (with a query service).
2. On each action: `[HttpGet(...)]`, `[ContentCache(ContentAreaIds.X, …)]` (areas in `ETag` order; `Cacheable = false` for random endpoints), and `[ProducesResponseType]` for 200, 304, the 4xx it returns, 429 and 503.
3. Errors: add a slug to `ContentProblemTypes` and a factory to `ContentProblems` (both in `Content/Api/ContentProblems.cs`), return `Problem(ContentProblems.X(...))`. Never `NotFound()`/`BadRequest()`: they are not `problem+json` with our slugs.
4. Body: a `XResponse(int ContentVersion, …)` record in `Content/Dtos/`, built with `ContentVersion` and `Snapshot` from the base class. Query services go in `Content/Queries/` and are registered in `AddContentApi`.
5. If the change alters an existing response's fields, bump `ContentApiShape.ShapeRevision`.
6. Tests: an endpoint class in `LearnGreekAPI.IntegrationTests` with `[Collection(ContentApiCollection.Name)]` taking `ContentApiFixture` (copy `ContentApiFoundationTests`): `fixture.Factory.CreateClient()`, `HttpAssert.JsonAsync`/`ProblemAsync`, and `Commands.Reset()` then `Commands.Count` for the number of SQL commands (warm the snapshot with one request first). `EveryV1EndpointHasTheContentPolicies` checks the new action's policies and `[ContentCache]` automatically. Pure helpers get unit tests in `LearnGreekAPI.Tests/Content/Api/` (`TestContent.Snapshot` is a database-free snapshot of the 27 real books).

**Divergences from the rest of this document** (the sections below are updated to match):

| # | Design said | As built | Why |
| --- | --- | --- | --- |
| 1 | `AddContentApi(builder.Configuration)` | `AddContentApi()`; settings are read from `IConfiguration` in DI when first needed | Settings given by a test host (`WebApplicationFactory`) then always apply. |
| 2 | `AddProblemDetails()`, `ContentProblems.ToResult(problem, HttpContext)` returning `ObjectResult` | No `AddProblemDetails()`. `ContentProblems.WriteAsync` writes every content error; actions return `ContentProblemResult` (`IActionResult`). | `[Produces("application/json")]` on the base class would rewrite an `ObjectResult`'s content type to `application/json`; one writer also serves the filter, the fallback, the rate limiter and the exception handler. Leaving `AddProblemDetails()` out keeps the auth and score endpoints' error behaviour exactly as before. |
| 3 | `ContentSnapshot` record with `CheckedAt` | `ContentSnapshot` class (`Create(areas, BookRow[], VerseIndexEntry[])`, no database); the store keeps the re-check time | The snapshot stays immutable when only the check time moves. |
| 4 | The fallback answers 404 `not-found` | 404 `not-found` for GET; any other method gets 405 `method-not-allowed` with `Allow: GET` (new slug) | The fallback also catches `POST /api/v1/books` and `HEAD /api/v1/books` (MVC does not map HEAD to GET), which would otherwise say 404 for a path that exists. |
| 5 | `Vary: Accept-Encoding` on 304 | Also on every 2xx content response | The compression middleware adds it only when it compresses. |
| 6 | `v` present and not an integer → 400 | Also 400 when `v` is repeated or does not fit an `int` | |
| 7 | Unit-test `[ContentCache]` with a fake store | Its rules (`ContentCacheRules`: `ETag`, `If-None-Match`, `v`, `Cache-Control`) are unit-tested; the filter itself is tested end to end on the seeded database | No interface needed for the store; the end-to-end tests cover the 304, 503 and 400 paths. |
| 8 | `ContentQueryParameters.cs` in C3.1's layout | Not created: C3.1's only parameter is `v` (`ContentCacheRules.TryParseV`). C3.2 creates it for `include`. | |
| 9 | Book alias test: "108 keys map to exactly 27 books" | 108 aliases, no key naming two books; distinct keys are fewer (Acts is both OSIS code and name) | |
| 10 | — | `ContentSeedBuilder.OsisCodes` is public, so the alias test uses the seed's OSIS codes without a database | |
| 11 | Filter order unspecified | `[ContentCache]` runs before `[ApiController]`'s model-state filter, so 503 and 304 come before a 400 | |

#### C3.2 as built: verses, and where it differs

**Code.** `VersesController` (`verses/random` is a literal route, so it wins over `verses/{reference}`); `Content/Queries/`: `VerseQueries` (with `ProjectWords`, the one token projection, also used by the contract test), `WordMapper` and `WordRow`, `WordListLookup`, `RandomVerseSelection`; `Content/Dtos/`: `VerseDtos.cs`, `ParsingDto.cs` (`ParsingDto`, `LemmaRefDto`); `Content/Api/ContentQueryParameters.cs` (`include`, repeatable values, bounded integers); `LegacyParse.ForWord(parsing, article)` and `LenientArticle` in `Content/Legacy/LegacyParse.cs`. `LegacyParse.Describe` is unchanged, so `Parsings.Description` and the seed (`ContentSeeder.LogicVersion`) are unchanged. Tests: `VerseEndpointTests`, `LegacyParseContractTests` and `legacy-parse-golden.json` (40 hand-checked words) in the integration project; `CompatibilityChecks.cs` (the C# port of every check in 5.4) lives in `LearnGreekAPI.Tests/Content/` and is linked into the integration project.

**Vocative + nominative.** The seed stores the legacy lexicon's `V` case letter as cases `vocative` + `nominative` (code `…-VN…`, 38 parsings). No token of the SR text uses them (in-context vocatives are vocative only); they reach students only through lexicon forms (C3.5). For them: `parsing.cases` is `["nominative", "vocative"]` (every `cases` and `genders` array in the API is in `ContentVocabulary` order, whatever order the row stores); the description and `legacyParse` say `Vocative or nominative` (5.2 order); the grids then accept nominative (A3) and do not show the vocative-only marker (A1), as today's `Vocative or nominative` descriptions did. A plain vocative (`N-VSM`) shows the marker and accepts no case cell (open question 13.1).

**Contract test numbers (seeded database, C2 seed version 1).** 1,132 parsings and 137,361 tokens checked, every check of 5.4 holds, stored `Description` equals `LegacyParse.Describe` for every parsing. Tokens with no list item (threshold set at this count): article 4 (`ἥ`), preposition 19 (`χάριν` 9, `ἓν` 5, `ἐναντίον` 5), conjunction 2 (`ἱνα`, `ὡσει`). 87 article tokens are vocative in context (`T-VSM` 34, `T-VPM` 33, `T-VSF` 10, `T-VSN` 5, `T-VPN` 3, `T-VPF` 2) while their list item (`ὁ`, `οἱ` …) says nominative: they accept nominative, not vocative, exactly as today (reported, not a failure).

**Measured** (local, PostgreSQL 16 in Docker, Release build): John 1:5 (13 words, typical; the mean is 17) 7.7 KB, 1.9 KB gzip, about 4 ms in the server; the largest verse, Revelation 20:4 (58 words, not about 80) 33.7 KB, 5.6 KB gzip, about 4 ms.

| # | Design said | As built | Why |
| --- | --- | --- | --- |
| 1 | Verse by reference: exactly 3 SQL commands | 3 when the verse has an article, preposition or conjunction; 2 otherwise (Matthew 1:1). `include=text`: 1 | Section 8 already says the word-list query is skipped when there are no keys; the acceptance test uses John 1:5 (3) and checks Matthew 1:1 (2) and the largest verse (3) |
| 2 | Article with no list item: both fields from the in-context parsing | `acceptedParsing` from the parsing; `legacyParse` is the ordinary `Code｜definite article, {case}, {number}, {gender}` (5.2), not the JSON form | The JSON form writes `"vocative"` in lower case, so a vocative article would not show the marker (A1). Today 4 tokens (`ἥ`, nominative) use the fallback; no frontend code parses the article string as JSON |
| 3 | `acceptedParsing` arrays "in canonical order" | Also `parsing.cases`/`parsing.genders` | One rule for every array; matters only for vocative + nominative |
| 4 | `verses/random` body: 4.4 plus `excludeIgnored` | Key order `contentVersion`, `excludeIgnored`, `verse` | The flag is read before the large `verse` object |
| 5 | `verses/random` parameter errors: 400 | Unknown `book` alias → 400 `invalid-parameter` (`errors.book`); `chapter` 1–999 (a chapter the book lacks → 404 `no-matching-verse`); `include` repeated → 400. `exclude`: malformed → 400; well-formed but not a verse of this edition (`Matt.17.21`, `40099001`) → ignored; more than 100 values (after splitting commas) → 400. `v` is ignored | An unknown book is a client error, not an empty result; excluding a verse that cannot be drawn changes nothing |
| 6 | `strong`: `G2424` | `G` + the number, no zero padding, `.{suffix}` when the suffix is not 0 | As the example |
| 7 | `ContentQueryParameters`: enums, repeatables, `exclude` | `TryParseInclude`, `SplitRepeatable`, `TryParseInt` only | Enumerations arrive with C3.5, which can add them here |
| 8 | Golden file "about 30 words" | 40, with a `check` note each, including an in-context vocative article (Matthew 11:26 `ὁ`) and a possessive with a plural possessor (Romans 15:4 `ἡμετέραν`) | |

**For C4 (frontend).** Map words as 12 says (`toLegacyWord`). Only articles have `acceptedParsing`; only prepositions and conjunctions have `quizGloss` (never empty). `legacyParse` of an article is the JSON form for list spellings and the ordinary grammar for the 4 fallback tokens: treat it only as a string. Vocative articles accept nominative (list behaviour). `previousRef`/`nextRef` already skip omitted verses. `verses/random`: send `exclude` (at most 100) and clear the seen-list when `excludeIgnored` is true.

### C3.2 Verses

- `VerseQueries`, `WordMapper`, `ParsingDto`, `LegacyParse` (section 5), `WordListLookup`.
- Acceptance:
  - [ ] `GET /api/v1/verses/40001001` and `GET /api/v1/verses/Matt.1.1` return the same body; `ref` and `osisRef` are both present.
  - [ ] Matthew 1:1 `Ἰησοῦ` has `parsing.cases = ["genitive"]` and `legacyParse` starting `N-GSM-P｜Noun, genitive, singular, masculine`.
  - [ ] An ambiguous article (`τὸ` in John 1:5, `καὶ τὸ φῶς …`) has `acceptedParsing.cases = ["nominative", "accusative"]` (whatever its `articles` list item holds), `parsing.cases` with its single in-context case, and `legacyParse` equal to `{"case":["nominative","accusative"],"number":"singular","gender":["neuter"]} definite article` in exactly that key order and spacing.
  - [ ] Every preposition and conjunction word has a non-null `quizGloss`; every other word has `null`.
  - [ ] `previousRef`/`nextRef` roll over chapters and books and skip omitted verses (Matthew 17:20 → 17:22); `40001001` has `previousRef: null`, `66022021` has `nextRef: null`.
  - [ ] `include=text` returns `words: null` and runs one query.
  - [ ] Every error case in 5.7 returns its status and slug.
  - [ ] `verses/random` with `book=3JN` returns only 3 John verses; with every 3 John verse in `exclude` returns one anyway with `excludeIgnored: true`; responses have `Cache-Control: no-store` and no `ETag`.
  - [ ] Verse by reference runs exactly 3 SQL commands (verse row, tokens, word-list items), asserted with the command interceptor.
  - [ ] The `legacyParse` contract test (11.3) passes over every parsing and every token in the seeded database.

### C3.3 Word lists

- Acceptance:
  - [ ] `GET /api/v1/grammar/word-lists` lists the 6 lists with `itemCount`.
  - [ ] `GET /api/v1/grammar/word-lists/prepositions` returns all 80 items in `SortOrder` with `gloss` (103 before the seed merged duplicates by match key; lists: articles 25, pronouns 317, prepositions 80, conjunctions 74, adverbs 251, interjections 7, 754 items in all); `pronouns` items carry a `parsing` object; `articles` items carry `data` as a JSON object (not a string).
  - [ ] Unknown id → 404 `word-list-not-found`. `ETag` uses the `grammar` area.

#### C3.3 as built

`GrammarController` (`api/v1/grammar`, so C3.6 adds paradigms beside it), `WordListQueries` in `Content/Queries/`, `GrammarDtos.cs`, and `ParsingDto.cs` (the 4.3 `Parsing` shape; C3.2 reuses it). Tests: `ContentApiWordListTests`. Divergences and precisions:

| # | Design said | As built | Why |
| --- | --- | --- | --- |
| 1 | 103 prepositions; largest list 371 items | 80 prepositions; `pronouns` is the largest list with 317 items; 754 items in 6 lists | The seed merged items whose match keys collide (capitalised duplicates). Numbers above corrected. |
| 2 | `id` not matching `^[a-z-]{1,40}$` → 400 | 400 `invalid-parameter` with `errors.id` | Same slug as every other bad parameter. |
| 3 | 404 `word-list-not-found` | Also carries an `id` extension member | Like `reference` on the verse errors. |
| 4 | `word-lists/{id}`: 2 queries | 2 commands, 1 when the list does not exist; `itemCount` is the number of items returned (no count query) | |
| 5 | `data` for articles | `data` is passed through for every item that has it: articles (`case`/`number`/`gender`), adverbs and interjections (`{"GN": "G55"}`, the source's Strong's number) | It is what the table holds; prepositions, conjunctions and pronouns have none. |
| 6 | Items in `SortOrder` | `SortOrder`, then `Id` | `SortOrder` has gaps (positions in the source files before merging) but no ties; the tie-break keeps the order total anyway. |
| 7 | Fixed list order | A list not named in 4.6 would follow the six, by id | None exists today. |
| 8 | `Parsing.cases`/`genders` | Serialised from `string[]?` | Projected straight from the `text[]` columns. |

### C3.4 Vocabulary

- Acceptance:
  - [ ] `GET /api/v1/vocabulary/decks` returns 30 decks in `SortOrder` with `entryCount`; ids exactly as the frontend saves them (`general:most-common`, `book:1%20Corinthians:rare-25-49`).
  - [ ] `GET /api/v1/vocabulary/decks/{deckId}/entries` works with the deck id URL-encoded as one path segment (`book%3A1%2520Corinthians%3Arare-25-49`), returns entries in deck order with `bookFrequency` for book decks and `null` for frequency decks.
  - [ ] Unknown deck → 404 `deck-not-found`. `ETag` uses the `vocabulary` area.

### C3.5 Verb forms

- Acceptance:
  - [ ] Filters behave as the table in 4.9 (one test per row, including `voice=middle` matching `middle-passive` forms, `tense=perfect` not matching imperfect or pluperfect, `type=finite`).
  - [ ] `count=10` returns 10 distinct forms; `exclude` is honoured; exhaustion rules in 4.9 hold; `weight=frequency` never returns a form with frequency 0.
  - [ ] Filters matching nothing → 404 `no-matching-form` with the normalised filters echoed.
  - [ ] Facet counts equal the `total` that `forms/random` reports for the same filters with that one value substituted (property test over a few filter combinations).
  - [ ] `forms/random` is `no-store`; `forms/facets` is cacheable on the `text` area.

### C3.6 Paradigms

- Acceptance:
  - [ ] List returns 23 paradigms in `SortOrder`; `?include=cells` returns them with cells in two SQL commands, not 24.
  - [ ] `segments` is a JSON array (not a string); `rows`/`columns` are in canonical order.
  - [ ] Unknown id → 404 `paradigm-not-found`. `ETag` uses the `grammar` area.

### Later slices

C3.7 to C3.10 follow the same patterns; their contracts are sketched in section 6 and finalised by the session that builds them, which updates this document in its pull request.

---

## 3. Rules shared by every endpoint

- **Base path** `/api/v1/`. Public (`[AllowAnonymous]`), `GET` only, JSON (`application/json; charset=utf-8`), camelCase, `null` values written (not omitted) so every field in the tables below is always present.
- **Unknown query parameters are ignored.** Known parameters with bad values return 400 `invalid-parameter` with an `errors` object naming each parameter.
- **Enumerated values** (`tense`, `voice`, `partOfSpeech` …) are case-insensitive and trimmed, then lower-cased; allowed values are those in `ContentVocabulary`. The error lists the allowed values, so an agent can correct itself.
- **Repeatable parameters** accept repetition and commas: `book=MAT&book=JHN` and `book=MAT,JHN` are the same. Within one parameter values are OR-ed; across parameters, AND-ed.
- **Integers** are invariant-culture, no sign, no leading `+`. Out-of-range → 400.
- **Response envelope**: every success body is an object with `contentVersion` (integer) first, then the payload. Never a bare array.
- **Caching headers**: section 9.3.
- **Authorization header** is ignored by content endpoints; clients should not send it (a request with `Authorization` is not stored by shared caches even with `public`).

---

## 4. Endpoint contracts for the website slices

Types: `int`, `string`, `bool`, `T[]`, `object`; `?` marks nullable. All example numbers are illustrative.

### 4.1 `GET /api/v1/content/version` (C3.1)

No parameters. Areas: `all`. `Cache-Control: public, max-age=60` (shorter than other content, since this is the "anything new?" call).

```json
{
  "contentVersion": 42,
  "areas": { "text": 40, "vocabulary": 38, "grammar": 12 },
  "attribution": [
    { "area": "text", "source": "Statistical Restoration Greek New Testament, Center for New Testament Restoration (2022)", "license": "CC BY 4.0", "url": "https://greekcntr.org" }
  ]
}
```

| Field | Type | Notes |
| --- | --- | --- |
| `contentVersion` | int | The `all` area version |
| `areas` | object of int | `text`, `vocabulary`, `grammar` |
| `attribution` | object[] | From a constant in code (`ContentAttribution.cs`). The gloss attribution is added when the owner confirms it (open decision in PLAN.md). |

Status: 200, 304, 429, 503 `content-unavailable`.

### 4.2 `GET /api/v1/books` (C3.1)

No parameters. Areas: `text`. Served from the snapshot (no query). About 4 KB.

```json
{
  "contentVersion": 40,
  "books": [
    {
      "id": 40, "usfm": "MAT", "osis": "Matt", "name": "Matthew",
      "greekTitle": "Κατὰ Μαθθαῖον", "greekShortTitle": "Μαθθαῖον",
      "chapterLastVerses": [25, 23, 17, 25, 48, 34, 29, 34, 38, 42, 30, 50, 58, 36, 39, 28, 27, 35, 30, 34, 46, 46, 39, 51, 46, 75, 66, 20],
      "missingVerses": { "16": [3], "17": [21], "18": [11], "23": [14] }
    }
  ]
}
```

| Field | Type | Notes |
| --- | --- | --- |
| `id` | int | 40–66, the legacy code |
| `usfm`, `osis`, `name`, `greekTitle`, `greekShortTitle` | string | |
| `chapterLastVerses` | int[] | Index 0 = chapter 1. Highest verse number in the chapter: the same meaning as today's `newTestament[book].chapterVerseIndex` |
| `missingVerses` | object | Chapter number (as a string key) → verse numbers absent from this edition. `{}` when none. 18 chapters in all. |

Books are in `SortOrder`. Status: 200, 304, 429, 503.

### 4.3 Shared shapes: lemma reference, parsing, word

`LemmaRef`

| Field | Type | Notes |
| --- | --- | --- |
| `id` | int | |
| `text` | string | `Ἰησοῦς` |
| `strong` | string | `G2424`, or `G4139.5` when `StrongSuffix` ≠ 0 |
| `gloss` | string | |

`Parsing` (every value lower case, from `ContentVocabulary`)

| Field | Type | Notes |
| --- | --- | --- |
| `code` | string | `V-2AAI-3S` |
| `partOfSpeech` | string | |
| `subtype` | string? | |
| `tense` | string? | |
| `isSecondForm` | bool | |
| `voice` | string? | `active`, `middle`, `passive`, `middle-passive` |
| `isDeponent` | bool | |
| `mood` | string? | |
| `person` | int? | 1–3 |
| `cases` | string[]? | |
| `number` | string? | |
| `genders` | string[]? | |
| `description` | string | `Parsings.Description` as stored (human-readable) |

`Word` (an item of `verse.words`)

| Field | Type | Notes |
| --- | --- | --- |
| `position` | int | 1-based |
| `text` | string | Spelling, no punctuation except `ʼ` |
| `prefix`, `suffix` | string | `""` when none. Display text is `prefix + text + suffix`. |
| `formId` | int | |
| `lemma` | LemmaRef | |
| `gloss` | string | `Token.Gloss ?? WordForm.Gloss ?? Lemma.Gloss` |
| `parsing` | Parsing | In-context parsing |
| `legacyParse` | string | Section 5. Removed in C7. |
| `acceptedParsing` | object? | Articles only (5.5): `{ "cases": string[], "numbers": string[], "genders": string[] }`. `null` for every other word. |
| `quizGloss` | string? | Prepositions and conjunctions only (5.6). `null` otherwise. |

### 4.4 `GET /api/v1/verses/{ref}` (C3.2)

| Parameter | In | Rules | Default |
| --- | --- | --- | --- |
| `ref` | path | 5.7 | required |
| `include` | query | `words` or `text` | `words` |
| `v` | query | integer | none |

Areas: `text`, `grammar`.

```json
{
  "contentVersion": 40,
  "verse": {
    "ref": "40001001",
    "osisRef": "Matt.1.1",
    "book": { "id": 40, "osis": "Matt", "name": "Matthew", "greekShortTitle": "Μαθθαῖον" },
    "chapter": 1,
    "verseNumber": 1,
    "text": "Βίβλος γενέσεως ˚Ἰησοῦ ˚Χριστοῦ, υἱοῦ Δαυὶδ, υἱοῦ Ἀβραάμ:",
    "previousRef": null,
    "nextRef": "40001002",
    "words": [
      {
        "position": 3, "text": "Ἰησοῦ", "prefix": "˚", "suffix": "", "formId": 8812,
        "lemma": { "id": 2411, "text": "Ἰησοῦς", "strong": "G2424", "gloss": "Jesus" },
        "gloss": "Jesus",
        "parsing": { "code": "N-GSM-P", "partOfSpeech": "noun", "subtype": "person", "tense": null, "isSecondForm": false, "voice": null, "isDeponent": false, "mood": null, "person": null, "cases": ["genitive"], "number": "singular", "genders": ["masculine"], "description": "Noun, genitive, singular, masculine, Person" },
        "legacyParse": "N-GSM-P｜Noun, genitive, singular, masculine, Person",
        "acceptedParsing": null,
        "quizGloss": null
      }
    ]
  }
}
```

| Field | Type | Notes |
| --- | --- | --- |
| `verse.ref` | string | 8 digits, zero-padded: the `VerseScores.VerseReference` format |
| `verse.osisRef` | string | `Matt.1.1` |
| `verse.book` | object | `id`, `osis`, `name`, `greekShortTitle` |
| `verse.chapter`, `verse.verseNumber` | int | |
| `verse.text` | string | `Verses.Text` |
| `verse.previousRef`, `verse.nextRef` | string? | Neighbouring existing verses in canonical order, across chapters and books; `null` at the ends |
| `verse.words` | Word[]? | In `position` order; `null` when `include=text` |

Status: 200, 304, 400 `invalid-reference` / `invalid-parameter`, 404 `book-not-found` / `chapter-not-found` / `verse-not-found` / `verse-omitted`, 429, 503.

### 4.5 `GET /api/v1/verses/random` (C3.2)

| Parameter | Rules | Default |
| --- | --- | --- |
| `book` | repeatable; any book alias (5.7) | all books |
| `chapter` | int ≥ 1; allowed only with exactly one `book` (else 400) | all |
| `minWords`, `maxWords` | int 1–200; `minWords ≤ maxWords` | none |
| `exclude` | repeatable references (either form); at most 100 | none |
| `include` | `words` or `text` | `words` |

Response: the same body as 4.4 plus a top-level `"excludeIgnored": bool`. `Cache-Control: no-store`, no `ETag`; `If-None-Match` is ignored.

Selection: uniform over the verses that match the filters, minus `exclude` (5.8). Status: 200, 400, 404 `no-matching-verse` (filters match nothing, for example `chapter` beyond the book), 429, 503.

### 4.6 `GET /api/v1/grammar/word-lists` (C3.3)

No parameters. Areas: `grammar`.

```json
{
  "contentVersion": 12,
  "wordLists": [
    { "id": "prepositions", "name": "Prepositions", "description": "…", "purpose": "quiz-gloss", "itemCount": 80 }
  ]
}
```

Order: `articles`, `pronouns`, `prepositions`, `conjunctions`, `adverbs`, `interjections` (by `Id` in that fixed order; the table has no sort column).

### 4.7 `GET /api/v1/grammar/word-lists/{id}` (C3.3)

`id`: `^[a-z-]{1,40}$`, else 400. Areas: `grammar`. No paging (largest list is `pronouns`, 317 items, about 120 KB, 20 KB with Brotli).

```json
{
  "contentVersion": 12,
  "wordList": { "id": "prepositions", "name": "Prepositions", "description": "…", "purpose": "quiz-gloss", "itemCount": 80 },
  "items": [
    { "id": 501, "text": "διʼ", "matchKey": "διʼ", "gloss": "through/because of", "parsing": null, "data": null }
  ]
}
```

| Item field | Type | Notes |
| --- | --- | --- |
| `id` | int | |
| `text`, `matchKey` | string | |
| `gloss` | string? | |
| `parsing` | Parsing? | Pronouns, adverbs, interjections, articles |
| `data` | object? | Parsed from `jsonb` and re-emitted as a JSON object, not a string |

Items in `SortOrder`. Status: 200, 304, 400, 404 `word-list-not-found`, 429, 503.

### 4.8 Vocabulary (C3.4)

`GET /api/v1/vocabulary/decks`, areas `vocabulary`:

```json
{
  "contentVersion": 38,
  "decks": [
    { "id": "general:most-common", "kind": "frequency", "name": "Most Common", "description": "500+ occurrences", "bookId": null, "minFrequency": 500, "maxFrequency": null, "entryCount": 54 },
    { "id": "book:Matthew:rare-25-49", "kind": "book", "name": "Matthew", "description": "25–49 NT occurrences", "bookId": 40, "minFrequency": 25, "maxFrequency": 49, "entryCount": 201 }
  ]
}
```

`GET /api/v1/vocabulary/decks/{deckId}/entries`: `deckId` is one path segment, URL-encoded by the client with `encodeURIComponent` (so `book:1%20Corinthians:rare-25-49` travels as `book%3A1%2520Corinthians%3Arare-25-49`), at most 100 characters after decoding.

```json
{
  "contentVersion": 38,
  "deck": { "id": "book:Matthew:rare-25-49", "kind": "book", "name": "Matthew", "description": "25–49 NT occurrences", "bookId": 40, "minFrequency": 25, "maxFrequency": 49, "entryCount": 201 },
  "entries": [
    { "id": 812, "headword": "δένδρον, -ου, τό", "gloss": "tree", "frequency": 25, "bookFrequency": 12, "lemmaId": 1190 }
  ]
}
```

| Entry field | Type | Notes |
| --- | --- | --- |
| `id` | int | |
| `headword` | string | Exactly as saved progress uses it |
| `gloss` | string | |
| `frequency` | int | Today it is a string in the bundle; the client stops calling `Number()` on it |
| `bookFrequency` | int? | Book decks only |
| `lemmaId` | int? | |

Entries in deck `SortOrder`. Status: 200, 304, 400, 404 `deck-not-found`, 429, 503.

### 4.9 `GET /api/v1/forms/random` (C3.5)

| Parameter | Values | Default | Matches |
| --- | --- | --- | --- |
| `partOfSpeech` | repeatable | `verb` | `Parsing.PartOfSpeech` |
| `type` | `finite`, `participle`, `infinitive`; repeatable | any | finite = mood in (indicative, subjunctive, optative, imperative) |
| `tense` | repeatable | any | exact (`perfect` does not match `imperfect` or `pluperfect`) |
| `voice` | repeatable | any | `active` = active; `middle` = middle or middle-passive; `passive` = passive or middle-passive; `middle-passive` = middle-passive only |
| `deponent` | `true`, `false` | either | `IsDeponent` |
| `mood` | repeatable | any | exact; combined with `type` by AND |
| `person` | `1`–`3` or `first`/`second`/`third`; repeatable | any | |
| `number`, `case`, `gender` | repeatable | any | `case`/`gender` match when the value is in the `Cases`/`Genders` array |
| `lemmaId` | int | any | |
| `inText` | `true`, `false` | `true` | `true`: `Frequency > 0` (forms in the SR text); `false`: also lexicon-only forms |
| `weight` | `uniform`, `frequency` | `uniform` | `frequency` implies `inText=true` |
| `count` | 1–50 | 1 | |
| `exclude` | form ids, repeatable; at most 200 | none | |

```json
{
  "contentVersion": 40,
  "total": 1184,
  "remaining": 1174,
  "excludeIgnored": false,
  "forms": [
    {
      "formId": 30211, "text": "ἐλάβομεν", "frequency": 3,
      "lemma": { "id": 2878, "text": "λαμβάνω", "strong": "G2983", "gloss": "to take/receive" },
      "gloss": "to take/receive",
      "parsing": { "code": "V-2AAI-1P", "partOfSpeech": "verb", "subtype": null, "tense": "aorist", "isSecondForm": true, "voice": "active", "isDeponent": false, "mood": "indicative", "person": 1, "cases": null, "number": "plural", "genders": null, "description": "Verb, 2nd aorist, active, indicative, first, plural" },
      "legacyParse": "V-2AAI-1P｜Verb, 2nd aorist, active, indicative, first, plural"
    }
  ]
}
```

| Field | Type | Notes |
| --- | --- | --- |
| `total` | int | Forms matching the filters, ignoring `exclude` |
| `remaining` | int | Matching forms not in `exclude` |
| `excludeIgnored` | bool | 5.8 |
| `forms[].gloss` | string | `WordForm.Gloss ?? Lemma.Gloss` (replaces `wordUsages[verb.word].gloss`) |
| `forms[].legacyParse` | string | `Code｜description` (5.2); never the article form |

`Cache-Control: no-store`. Status: 200, 400, 404 `no-matching-form` (with `"filters": { … }` echoing the normalised filters), 429, 503.

For C6, the Verb Practice menu maps to: Type → `type` (`Verb` → `finite`); Tense → `tense`; Voice `Active`/`Middle`/`Passive` → `voice=…&deponent=false`, `Deponent` → `deponent=true`; Mood, Person, Number → same names. This replaces `randomVerb`, `hasMatchingVerb` and the `"imperfect"`/`"pluperfect"` exclusions.

### 4.10 `GET /api/v1/forms/facets` (C3.5)

Same filters as 4.9 except `count`, `exclude`, `weight`. Areas: `text` (cacheable).

```json
{
  "contentVersion": 40,
  "total": 6120,
  "facets": {
    "type": { "finite": 4590, "participle": 1100, "infinitive": 430 },
    "tense": { "present": 2210, "imperfect": 540, "future": 700, "aorist": 2300, "perfect": 340, "pluperfect": 30 },
    "voice": { "active": 3900, "middle": 1200, "passive": 1500, "middle-passive": 300 },
    "deponent": { "true": 1200, "false": 4920 },
    "mood": { "indicative": 3100, "subjunctive": 600, "optative": 30, "imperative": 860, "infinitive": 430, "participle": 1100 },
    "person": { "1": 900, "2": 1300, "3": 2400 },
    "number": { "singular": 3600, "plural": 2500 },
    "case": { "nominative": 400, "genitive": 200, "dative": 150, "accusative": 300, "vocative": 5 },
    "gender": { "masculine": 600, "feminine": 300, "neuter": 200 }
  }
}
```

Rule: the count shown for value *x* of dimension *D* is the `total` that `forms/random` would report with the current filters, except that *D*'s filter is replaced by *x*. Every allowed value appears, with 0 where nothing matches. Verb Practice greys out zero choices instead of `alert(...)`.

### 4.11 Paradigms (C3.6)

`GET /api/v1/grammar/paradigms`, query `include` = `cells` or omitted. Areas: `grammar`.

```json
{
  "contentVersion": 12,
  "paradigms": [
    {
      "id": "aorist-active-indicative", "name": "Aorist Active Indicative", "kind": "verb",
      "tense": "aorist", "voice": "active", "mood": "indicative", "isSecondForm": false,
      "exampleLemma": "λύω", "rowAxis": "person", "columnAxis": "number",
      "rows": ["first", "second", "third"], "columns": ["singular", "plural"],
      "cells": [
        { "row": "first", "column": "singular", "form": "ἔλυσα", "segments": [ { "type": "augment", "text": "ἔ" }, { "type": "stem", "text": "λυ" }, { "type": "ending", "text": "σα" } ] }
      ]
    }
  ]
}
```

- `cells` is `null` unless `include=cells`. `rows`/`columns` are the distinct keys present, in canonical order (person: first, second, third; number: singular, plural; case: nominative, genitive, dative, accusative, vocative; gender: masculine, feminine, neuter).
- `GET /api/v1/grammar/paradigms/{id}` returns `{ "contentVersion", "paradigm": { … with cells } }`; 404 `paradigm-not-found`.

---

## 5. `legacyParse`, articles, quiz glosses, randomness, references

### 5.1 What `legacyParse` is

For every word that is not an article:

```text
legacyParse = Parsing.Code + "｜" + LegacyParse.Describe(parsing)
```

`｜` is U+FF5C, as today. `LegacyParse.Describe` is a pure C# function of the parsing columns (`PartOfSpeech`, `Subtype`, `Tense`, `IsSecondForm`, `Voice`, `IsDeponent`, `Mood`, `Person`, `Cases`, `Number`, `Genders`), in `Content/Legacy/LegacyParse.cs`. It is computed at read time (a few string concatenations per word), so the compatibility contract lives in API code under test and does not depend on how the C2 seed words `Parsings.Description`. The C2 seed is encouraged to call the same function to fill `Description`, so the two agree; if it does not, nothing breaks.

For articles, see 5.5.

### 5.2 The grammar

A description is segments joined by `", "`. A segment whose column is null is left out (never `null`, never an empty segment).

Segment renderers:

| Segment | Rendering |
| --- | --- |
| case(s) | Values in the order vocative, nominative, genitive, dative, accusative, joined by `" or "`. `vocative` is written **`Vocative`** (capital V; the grids look for it). Examples: `genitive`; `Vocative`; `Vocative or nominative`. |
| number | `singular`, `plural` |
| gender(s) | Order masculine, feminine, neuter, joined by `" or "`: `masculine or neuter` |
| person | `first`, `second`, `third` |
| tense | `2nd ` + tense when `IsSecondForm`, else the tense: `present`, `imperfect`, `future`, `aorist`, `perfect`, `pluperfect`, `2nd aorist` |
| voice | not deponent: `active`, `middle`, `passive`, `middle or passive` (for `middle-passive`). Deponent: `Middle deponent`, `Passive deponent`, `Middle or Passive deponent`. Active + deponent cannot occur (the seed rejects it). |
| mood | `indicative`, `subjunctive`, `optative`, `imperative`; `Participle`, `Infinitive` (capitalised: the grids look for them) |

Descriptions by part of speech:

| Part of speech | Description |
| --- | --- |
| noun | `Noun, {case}, {number}, {gender}[, {label}]`; label by subtype: person `Person`, location `Location`, title `Title`, gentilic `Gentilic` |
| adjective | `Adjective, {case}, {number}, {gender}[, {label}]`; comparative `Comparative`, superlative `Superlative`, numeral `Numeral` |
| article | `definite article, {case}, {number}, {gender}` (used for `parsing.description`; `legacyParse` uses 5.5) |
| pronoun | `{Label} pronoun[, {person}], {case}, {number}[, {gender}]`; Label by subtype: `Personal`, `Relative`, `Demonstrative`, `Reflexive`, `Reciprocal`, `Possessive`, `Interrogative`, `Indefinite`, `Correlative`. Possessive: person is the possessor's person; the possessor's number is **not** written (change 13). |
| verb, finite | `Verb, {tense}, {voice}, {mood}, {person}, {number}` |
| verb, infinitive | `Verb, {tense}, {voice}, Infinitive` |
| verb, participle | `Verb, {tense}, {voice}, Participle, {case}, {number}, {gender}` |
| adverb | `Adverb` |
| conjunction | `Conjunction` |
| preposition | `Preposition` |
| particle | `Particle[, Negative \| , Interrogative]` by subtype |
| interjection | `Interjection` |
| indeclinable | hebrew: `Hebrew transliterated word (indeclinable)`; aramaic: `Aramaic transliterated word (indeclinable)` |

Examples: `V-2AAI-3S｜Verb, 2nd aorist, active, indicative, third, singular`; `V-PNP-NPM｜Verb, present, Middle or Passive deponent, Participle, nominative, plural, masculine`; `P-1GP｜Personal pronoun, first, genitive, plural`; `N-VSM｜Noun, Vocative, singular, masculine`.

What changes for a student compared with today: the parsing is the in-context one (owner decision); legacy typos and variants disappear (`Vocativee`, `NUmerical Indiclinable (A)`, `plural OR first`, `Either middle or passive`, trailing spaces); `Adverb or Adverb and particle combined` becomes `Adverb`; `Conjunction or conjunctive particle` becomes `Conjunction`; possessives lose the possessor number. None of these changes any grid's decision except the possessive fix (5.4).

### 5.3 How the client derives the other fields `parseWord` used to give

`parseWord` returned `{ word, parse, gNum, gloss }` and `wordSlice.setWord` derived `partOfSpeech` by re-reading `wordUsages`. From a verse word, C4 builds:

| Old field | New source |
| --- | --- |
| `word` | `text` (no punctuation, as `parseWord`'s `chosenWord`) |
| `parse` | `legacyParse` |
| `gNum` | `lemma.strong` (not displayed today) |
| `gloss` | `gloss` |
| `partOfSpeech` | `parsing.description.split(", ")[0]`: `Noun`, `Verb`, `definite article`, `Personal pronoun` … (`wordSlice.setWord` must stop reading `wordUsages`) |

### 5.4 The compatibility test set

Every substring test the frontend makes on the description today, with the invariant `legacyParse` (`L`) must satisfy for a parsing `P`. "⇔" means the test is true exactly when the condition holds. This list is the contract test (11.3), run over every parsing and every token in the database.

**Mode choice, `ParsingPractice/Word.jsx` `handleModeSelect`**

| # | Test | Invariant |
| --- | --- | --- |
| W1 | `L.includes("Interjection")` | ⇔ interjection |
| W2 | `L.includes("Hebrew transliterated word (indeclinable)")` | ⇔ indeclinable, subtype hebrew |
| W3 | mode "Noun and Adjective": `includes("Noun") \|\| includes("Adjective")` | ⇔ noun or adjective |
| W4 | mode "Pronoun": `includes("pronoun")` | ⇔ pronoun |
| W5 | other modes: `includes(mode)` for `definite article`, `Conjunction`, `Preposition`, `Verb`, `Particle`, `Adverb` | ⇔ article, conjunction, preposition, verb (finite, participle or infinitive), particle, adverb respectively |

**Verse score, `utils.js` `scoreVerse`** (each key found adds its points)

| # | Test | Invariant (points per word) |
| --- | --- | --- |
| S1 | keys `Adjective`, `Noun`, `Relative pronoun`, `Demonstrative pronoun`, `Reciprocal pronoun`, `Personal pronoun`, `Correlative pronoun`, `Adverb`, `Particle`, `definite article`, `Conjuction` (or `Conjunction` once F13 is merged), `Verb`, `Participle`, `Infinitive`, `Preposition` | noun 3, adjective 3, article 3, pronoun 3 for relative/demonstrative/reciprocal/personal/correlative and 0 for reflexive/possessive/interrogative/indefinite, adverb 1, particle 1, conjunction 0 today (4 after F13), preposition 4, finite verb 5, participle 10, infinitive 7, interjection 0, indeclinable 0. Same as today. |

The test computes the score with the real key table and compares it with the table above, so a word that accidentally contains a second key (for example `Particle` inside an adverb description) fails.

**Article, noun and adjective grid, `ParsingPractice/ArticleGrid.jsx`** (the default grid, used in "definite article" and "Noun and Adjective" modes)

| # | Test | Invariant |
| --- | --- | --- |
| A1 | `includes("Vocative") && !includes("nominative")` (shows the vocative marker) | ⇔ cases is exactly `[vocative]` |
| A2 | `includes("first") \|\| includes("second") \|\| includes("third")` (switches gender labels to persons) | ⇔ `person` not null; never for nouns, adjectives, articles |
| A3 | `includes(c)` for `nominative`, `genitive`, `dative`, `accusative` | ⇔ c ∈ cases (articles: c ∈ accepted cases) |
| A4 | `includes(n)` for `singular`, `plural` | ⇔ n = number (articles: n ∈ accepted numbers) |
| A5 | `includes(g)` for `masculine`, `feminine`, `neuter` | ⇔ g ∈ genders (articles: g ∈ accepted genders) |

**Pronoun grid, `ParsingPractice/PronounGrid.jsx`**

| # | Test | Invariant |
| --- | --- | --- |
| P1 | `includes("pronoun")` | ⇔ pronoun |
| P2 | `includes("Reflexive")`, `includes("Possessive")`, `includes("Personal")` | ⇔ subtype reflexive, possessive, personal |
| P3 | person, case, number, gender cells as A3–A5 plus `first`/`second`/`third` | ⇔ the parsing's own values. Possessive: number is the possessed word's number only (fixes today's double `singular … plural`). |

**Other grids**

| # | Test | Invariant |
| --- | --- | --- |
| G1 | `PrepositionGrid`: `includes("Preposition")` | ⇔ preposition |
| G2 | `ConjuctionGrid`: `includes("Conjunction")` | ⇔ conjunction |
| G3 | `AdverbGrid`: `includes("Adverb")` | ⇔ adverb |
| G4 | `ParticleGrid`: `includes("Particle")` | ⇔ particle |

**Verb grid, `Verbs/VerbGrid.jsx`** (Parsing Practice "Verb" mode and Verb Practice)

| # | Test | Invariant |
| --- | --- | --- |
| V1 | step one: `!includes("Participle") && !includes("Infinitive") && includes("Verb")`; `includes("Participle")`; `includes("Infinitive")` | ⇔ finite verb; mood participle; mood infinitive |
| V2 | tense cells `includes(t)` for `present`, `aorist`, `future`, `perfect`, `imperfect`, `pluperfect` | `L` contains exactly one tense word, which is `P.tense` (optionally after `2nd `). Substring behaviour is therefore today's, including `perfect` being found inside `imperfect`/`pluperfect` (the grid special-cases imperfect). |
| V3 | `includes("imperfect")`; `includes("2nd aorist")` | ⇔ tense imperfect; tense aorist with `IsSecondForm` |
| V4 | secondary endings: `includes("{T}, active, indicative, first, singular")` and `includes("{T}, active, indicative, third, plural")` for T = `imperfect`, `2nd aorist` | ⇔ that exact tense, active non-deponent, indicative, and that person and number. Pins the segment order and separator. |
| V5 | voice, on `L.toLowerCase()`: `includes("deponent")`; `includes("middle")`; `includes("passive")`; `includes("active")` | ⇔ `IsDeponent`; voice middle or middle-passive; voice passive or middle-passive; voice active |
| V6 | mood cells `includes(m)` for `indicative`, `subjunctive`, `imperative` | ⇔ mood m |
| V7 | person and number cells (finite); case, number, gender cells (participle) | as A3–A5 and P3 |
| V8 | vocative marker as A1 | as A1 |
| V9 | Verb Practice preselection: `L.toLowerCase().includes(value)` for the chosen tense, voice, mood, person, number | true for every form `forms/random` returns for those filters (follows from V2, V5 to V7 and the filter rules in 4.9) |

**Display, `ParsingPractice/CheckWord.jsx`** (on `partOfSpeech` from 5.3)

| # | Test | Invariant |
| --- | --- | --- |
| D1 | `includes("Noun" \| "Adjective" \| "Verb" \| "Adverb" \| "Particle" \| "Interjection")` | ⇔ that part of speech |
| D2 | `includes("Hebrew")`, `includes("Aramaic")` | ⇔ indeclinable hebrew, aramaic |

**Words to avoid.** As a consequence, no description may contain `Noun`, `Adjective`, `Verb`, `Adverb`, `Particle`, `Participle`, `Infinitive`, `Interjection`, `Preposition`, `Conjunction`, `pronoun`, `definite article`, `Vocative`, or any case, number, gender, person, tense, voice or mood word except where the parsing says so. The renderers in 5.2 only ever write those words from the matching column.

### 5.5 Articles stay lenient

For a word whose `parsing.partOfSpeech` is `article`:

- **Source.** The `articles` word list: the `WordListItems` row with `WordListId = 'articles'` and `MatchKey` equal to the word's `WordForm.MatchKey` (unique index `(WordListId, MatchKey)`). Its `Data` holds `{ "case": [...], "number": "...", "gender": [...] }` exactly as `greekArticles.js` today (`number` may also be an array if the seed ever stores one; both are handled).
- **`acceptedParsing`**: `{ "cases": Data.case, "numbers": [Data.number], "genders": Data.gender }`, each array in canonical order.
- **`legacyParse`**: `JSON.stringify(greekArticles[word]) + " definite article"`, reproduced exactly: keys in the order `case`, `number`, `gender`, no spaces, then one space and `definite article`. Example: `{"case":["nominative","accusative"],"number":"singular","gender":["neuter"]} definite article`. **Do not pass `Data` through as text**: PostgreSQL `jsonb` stores keys sorted by length (`case`, `gender`, `number`) and prints spaces after `:` and `,`. `LegacyParse.ForArticle` parses `Data` and writes the string itself.
- **Fallback** when no list item matches (a spelling the old list did not have): both fields are built from the in-context parsing (one case, number, gender), so the article is graded strictly for that word. The C3.2 contract test lists such tokens; the expectation is none or a handful, which C8 can add to the list.
- `parsing` still holds the strict in-context analysis, for clients that want it.

Because the article grid tests `includes(case)` on `legacyParse`, any case, number and gender in `acceptedParsing` is accepted, as today. When the grids move to structured fields (C4 follow-up), the article grid reads `acceptedParsing` and the others read `parsing`.

### 5.6 The preposition and conjunction quiz

- **Correct answer: `quizGloss`** on each word whose part of speech is `preposition` or `conjunction`. It is the `Gloss` of the `prepositions` or `conjunctions` list item (chosen by the word's part of speech) whose `MatchKey` equals the word's `WordForm.MatchKey`. If there is no such item, `quizGloss` is the word's `gloss`, so the student can still answer (today the quiz has no correct choice in that case).
- **Distractors**: the client loads `grammar/word-lists/prepositions` and `…/conjunctions` once per session and keeps today's `randomChoicesSelection` over `{ text: gloss }` built from the items. The grids compare `choice === quizGloss` instead of `greekPrepositions[word.word]`.
- Server-side distractors (for MCP) are not part of C3; M1 decides how agents quiz.

### 5.7 References and book aliases

**Accepted forms** for `{ref}` and `exclude`, after trimming, case-insensitive, at most 40 characters:

| Form | Pattern | Example |
| --- | --- | --- |
| Legacy | `^\d{8}$`: book (2 digits), chapter (3), verse (3) | `44021036` |
| Dotted | `^(?<book>[^.]+)\.(?<chapter>\d{1,3})\.(?<verse>\d{1,3})$` | `Acts.21.36`, `ACT.21.36`, `1Cor.1.1`, `1-Corinthians.1.1`, `44.21.36` |

**Book aliases.** A book is found by an alias key: the input lower-cased with spaces, hyphens and underscores removed. Each book has four aliases: its id (`44`), USFM code (`act`), OSIS code (`acts`), English name (`acts`, `1corinthians`). A unit test checks that the 108 keys map to exactly 27 books with no collision. Further abbreviations (`Jn`) are not accepted; the MCP server maps free text. The same aliases are used by `book` parameters and, later, `books/{book}`.

**Results** (checked against the snapshot, no query):

| Input | Status | `type` |
| --- | --- | --- |
| Neither pattern; chapter or verse 0; more than 40 characters | 400 | `invalid-reference` |
| Well-formed, book unknown (`39001001`, `Jub.1.1`) | 404 | `book-not-found` |
| Chapter beyond the book's last chapter | 404 | `chapter-not-found` |
| Verse beyond the chapter's last verse | 404 | `verse-not-found` |
| Verse inside the range but omitted by this edition (Matthew 17:21) | 404 | `verse-omitted` (detail names the edition) |

The response's `ref` is always the canonical 8-digit string, whatever form was asked for. No redirect.

### 5.8 Randomness

**Verses: in memory.** The snapshot (9.2) holds every verse as `(Ref, BookId, Chapter, TokenCount)` in canonical order: 7,914 entries, about 100 KB. `verses/random` filters that array (book set, chapter, word count), removes `exclude`, and picks one with `Random.Shared`. Then it loads that verse exactly as `verses/{ref}` does. This needs no SQL for the pick, is uniform over the matching verses, and is microseconds. It also replaces `PickVerse.nextVerse`/`prevVerse` (previous and next come from a binary search in the same array).

**Forms: PostgreSQL.** `WordForms` has about 21,800 rows (about 10,000 verbs). With the filters applied as joins to `Parsings`, `ORDER BY random() LIMIT @count` is a top-N heap sort over at most a few thousand rows: a few milliseconds, no index needed, and correct with any filter combination. Alternatives (random offset after `count(*)`, `TABLESAMPLE`) are faster only for much larger tables and are wrong or awkward with filters. Weighted by frequency: `ORDER BY -ln(random()) / "Frequency" LIMIT @count` (Efraimidis–Spirakis), which samples without replacement in proportion to frequency in the same single query; `Frequency > 0` is required. EF Core: `OrderBy(_ => EF.Functions.Random())`; if `Math.Log` of it does not translate, the weighted variant uses `FromSql` for the id list.

**`exclude` and `count` near exhaustion** (both endpoints):

| Situation | Result |
| --- | --- |
| Filters match nothing | 404 `no-matching-verse` / `no-matching-form` |
| Filters match, `exclude` leaves at least `count` | `count` distinct items, `excludeIgnored: false` |
| `exclude` leaves some but fewer than `count` (forms) | all remaining, fewer than `count`; `remaining` tells the client |
| `exclude` leaves none | `exclude` is ignored and items are drawn from all matches; `excludeIgnored: true`. The client clears its seen-list. |

Never an error for exhaustion: a client that forgets to reset still gets questions.

---

## 6. Endpoints for native apps and MCP (later slices)

Contracts follow section 5 of the schema design with the rules of sections 3 and 5 here. Decisions made now so later sessions do not reopen them:

- **C3.7** `books/{book}/chapters/{chapter}`: `{ contentVersion, book, chapter, verses: Verse[] }`, same `Verse` shape and `include` parameter; previous/next from the snapshot. Query in section 8. `forms?text=` and `forms/{formId}`: `text` is normalised with `GreekText` (10.4); matching order exact `MatchKey`, then with `ʼ` appended, then `FoldKey` when `match=folded`. Also publishes the OpenAPI document (10.6).
- **C3.8** `lemmas` (paged, `page` from 1, `pageSize` default 50, max 200, `total`), `lemmas/{id}` with `formsPage`; `vocabulary/entries` (paged). English `gloss` search uses the trigram index (`ILIKE '%…%'` on `Gloss`, which `gin_trgm_ops` serves).
- **C3.9** `tokens`: paged, filters as section 5.5 of the schema design plus the parsing filters of 4.9.
- **C3.10** `content/export/{area}?v=`: NDJSON, gzip, `immutable` with `v`, its own rate-limit policy (10 an hour per client). Streams rows with `AsAsyncEnumerable` and writes through a gzip stream; never materialises the area.

---

## 7. Code structure

### 7.1 Where things live

Controllers, as the project already does (`Controllers/AuthController.cs`, `VerseScoresController.cs`). Minimal APIs would save little and split the project's conventions; there is no strong reason to switch.

```text
LearnGreekAPI/
  Controllers/Content/                 namespace LearnGreekAPI.Controllers.Content
    ContentControllerBase.cs           shared attributes and helpers
    ContentVersionController.cs        api/v1/content
    BooksController.cs                 api/v1/books
    VersesController.cs                api/v1/verses
    GrammarController.cs               api/v1/grammar  (word lists, paradigms)
    VocabularyController.cs            api/v1/vocabulary
    FormsController.cs                 api/v1/forms
  Content/                             (exists from C2: GreekText, ContentModel, ContentVocabulary)
    Api/
      ContentApiServiceCollectionExtensions.cs   AddContentApi(), UseContentApi(), MapContentApiFallback(), ContentApiPaths
      ContentApiShape.cs                          ShapeRevision, ContentAreaIds
      ContentAttribution.cs                       sources and licences for content/version
      ContentSnapshot.cs, ContentSnapshotStore.cs  snapshot, BookCatalog, BookInfo, VerseIndex; the singleton store
      ContentCacheAttribute.cs                    the caching filter, ContentCacheRules, HttpContext helpers
      ContentProblems.cs                          slugs (ContentProblemTypes), factories, writer, ContentProblemResult
      ContentRateLimiting.cs                      content policy partition, OnRejected, ContentRateLimitSettings
      ContentQueryParameters.cs                   (from C3.2) parsing of enums, repeatables, exclude lists
      VerseReference.cs, BookAliases.cs
    Queries/                           one class per area, scoped, takes AppDbContext
      VerseQueries.cs, WordListQueries.cs, VocabularyQueries.cs, FormQueries.cs, ParadigmQueries.cs
    Dtos/                              records, one file per area
      VersionDtos.cs, BookDtos.cs (C3.1), VerseDtos.cs, ParsingDto.cs, GrammarDtos.cs, VocabularyDtos.cs, FormDtos.cs
    Legacy/
      LegacyParse.cs                   5.1–5.5; deleted with legacyParse in C7
```

Naming: controller `XController`, query service `XQueries` with `GetXAsync`/`ListXAsync`, response DTO `XResponse` (the envelope with `ContentVersion`), payload DTO `XDto`. Area names are constants in `ContentAreaIds` (`Text`, `Vocabulary`, `Grammar`, `All`) matching `ContentVocabulary.AreaIds`.

**Routing.** Each content controller has `[Route("api/v1/…")]`. The existing `[Route("api/[controller]")]` controllers are untouched; there is no overlap because no controller is named `V1`. `Program.cs` gains three lines: `builder.Services.AddContentApi();`, `app.UseContentApi();` (right after `UseForwardedHeaders`), and `app.MapContentApiFallback();` after `MapControllers`. Policy names go next to the existing `RateLimitPolicies.Auth` (`RateLimitPolicies.Content`) and a new `CorsPolicies.PublicContent` (with `CorsPolicies.AllowFrontend`), all at the end of `Program.cs`, which also declares `public partial class Program;`.

### 7.2 One endpoint end to end

```csharp
// Controllers/Content/ContentControllerBase.cs
[ApiController]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Content)]
[EnableCors(CorsPolicies.PublicContent)]
[ApiExplorerSettings(GroupName = "content-v1")]
[Produces("application/json")]
public abstract class ContentControllerBase : ControllerBase
{
    // Set by [ContentCache] before the action runs.
    protected ContentSnapshot Snapshot => HttpContext.GetContentSnapshot();
    protected int ContentVersion => HttpContext.GetContentVersion();

    protected IActionResult Problem(ContentProblem problem) => ContentProblems.ToResult(problem);
}
```

```csharp
// Controllers/Content/VersesController.cs
[Route("api/v1/verses")]
public sealed class VersesController(VerseQueries verses) : ContentControllerBase
{
    [HttpGet("{reference}")]
    [ContentCache(ContentAreaIds.Text, ContentAreaIds.Grammar)]
    [ProducesResponseType<VerseResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByReference(string reference, [FromQuery] string? include, CancellationToken ct)
    {
        if (!ContentQueryParameters.TryParseInclude(include, out var withWords, out var bad))
            return Problem(bad);
        if (!VerseReference.TryResolve(reference, Snapshot, out var verseRef, out var notFound))
            return Problem(notFound);                     // invalid-reference, book-/chapter-/verse-not-found, verse-omitted

        var verse = await verses.GetAsync(verseRef, withWords, Snapshot, ct);
        return Ok(new VerseResponse(ContentVersion, verse));
    }
}
```

```csharp
// Content/Queries/VerseQueries.cs
public sealed class VerseQueries(AppDbContext db)
{
    public async Task<VerseDto> GetAsync(VerseIndexEntry entry, bool withWords, ContentSnapshot snapshot, CancellationToken ct)
    {
        // 1. The verse row (unique index on Ref).
        var head = await db.Verses
            .Where(v => v.Ref == entry.Ref)
            .Select(v => new { v.Id, v.Text })
            .SingleAsync(ct);                             // existence already checked against the snapshot

        IReadOnlyList<WordDto>? words = null;
        if (withWords)
        {
            // 2. All words with form, lemma and parsing: one SQL statement, three joins,
            //    served by the unique index (VerseId, Position). Entities inside a projection
            //    would be tracked, hence AsNoTracking.
            var rows = await db.Tokens.AsNoTracking()
                .Where(t => t.VerseId == head.Id)
                .OrderBy(t => t.Position)
                .Select(t => new WordRow(
                    t.Position, t.Text, t.Prefix, t.Suffix, t.Gloss,
                    t.WordFormId, t.WordForm.MatchKey, t.WordForm.Gloss,
                    t.WordForm.Lemma, t.WordForm.Parsing))
                .ToListAsync(ct);

            // 3. Article, preposition and conjunction list items for this verse's keys: one query.
            var lists = await WordListLookup.LoadAsync(db, rows, ct);
            words = rows.Select(r => WordMapper.ToDto(r, lists)).ToList();
        }

        return VerseMapper.ToDto(entry, head.Text, snapshot, words);   // previous/next from the snapshot
    }
}
```

```csharp
// Content/Dtos/VerseDtos.cs (excerpt)
public sealed record VerseResponse(int ContentVersion, VerseDto Verse);

public sealed record WordDto(
    int Position, string Text, string Prefix, string Suffix, int FormId,
    LemmaRefDto Lemma, string Gloss, ParsingDto Parsing,
    string LegacyParse, AcceptedParsingDto? AcceptedParsing, string? QuizGloss);

// Content/Queries/WordMapper.cs (excerpt)
public static WordDto ToDto(WordRow r, WordListLookup lists)
{
    var article = r.Parsing.PartOfSpeech == "article" ? lists.Article(r.MatchKey) : null;
    var gloss = r.TokenGloss ?? r.FormGloss ?? r.Lemma.Gloss;
    return new WordDto(
        r.Position, r.Text, r.Prefix, r.Suffix, r.FormId,
        LemmaRefDto.From(r.Lemma), gloss, ParsingDto.From(r.Parsing),
        LegacyParse.ForWord(r.Parsing, article),
        r.Parsing.PartOfSpeech == "article" ? AcceptedParsingDto.ForArticle(r.Parsing, article) : null,
        lists.QuizGloss(r.Parsing.PartOfSpeech, r.MatchKey, fallback: gloss));
}
```

Every other endpoint copies this: parse and validate parameters with `ContentQueryParameters`, resolve against the snapshot, call one query service method, wrap in an `XResponse` with `ContentVersion`, and let `[ContentCache]` handle headers.

---

## 8. Query design

Rules: every query projects straight to rows or DTOs; no `Include` graphs (they multiply rows); no query inside a loop; anything that materialises an entity inside a projection uses `AsNoTracking`. A test helper (`CountingCommandInterceptor`) lets endpoint tests assert the number of SQL commands, which catches an accidental N+1.

| Endpoint | Queries | Shape | Indexes used (from C2) | Expected cost |
| --- | --- | --- | --- | --- |
| `content/version`, `books` | 0 | snapshot | n/a | < 0.1 ms |
| `verses/{ref}` | 3 (1 with `include=text`) | verse row by `Ref`; tokens ⋈ word forms ⋈ lemmas ⋈ parsings where `VerseId` ordered by `Position`; word-list items where `WordListId IN ('articles','prepositions','conjunctions') AND MatchKey = ANY(@keys)` (skipped when the verse has none) | `IX_Verses_Ref` (unique); `IX_Tokens_VerseId_Position` (unique); PKs of `WordForms`, `Lemmas`, `Parsings`; `IX_WordListItems_WordListId_MatchKey` (unique) | about 1–3 ms; about 17 rows (max about 80) |
| `verses/random` | pick in memory + as above | | | as above |
| `grammar/word-lists` | 1 | lists with correlated `count(*)` of items | `IX_WordListItems_WordListId_MatchKey` (leading column) | < 1 ms |
| `grammar/word-lists/{id}` | 2 | list row; items left-join parsings, `ORDER BY SortOrder` | same | ≤ 317 rows, about 2 ms |
| `vocabulary/decks` | 1 | decks with correlated `count(*)` of entries, `ORDER BY SortOrder` | PK `(DeckId, EntryId)` prefix | 30 rows, < 1 ms |
| `vocabulary/decks/{id}/entries` | 2 | deck row; deck entries ⋈ vocabulary entries where `DeckId`, `ORDER BY SortOrder` | PK `(DeckId, EntryId)` prefix | ≤ 249 rows, about 2 ms |
| `forms/random` | 3 (2 without `exclude`) | `count(*)` of word forms ⋈ parsings with filters; `count(*)` again with `Id <> ALL(@exclude)`; sample `ORDER BY random() LIMIT @count` projecting form, lemma, parsing | `IX_WordForms_ParsingId`, `IX_WordForms_LemmaId` (EF's FK indexes); `Parsings` is about 1,100 rows (a filter on it is a scan of nothing) | 3–15 ms over ≤ 10,000 verb forms |
| `forms/facets` | 1 | `SELECT p.<columns>, count(*) FROM WordForms f JOIN Parsings p … WHERE <non-parsing filters: inText, lemmaId> GROUP BY p.Id` → at most about 1,100 rows; every facet and `total` are then computed in C# from those rows (a pure function, unit-tested) | `IX_WordForms_ParsingId` | about 5 ms |
| `grammar/paradigms?include=cells` | 2 | paradigms `ORDER BY SortOrder`; all cells; stitched in C# | PKs | 23 + 138 rows, < 2 ms |
| `grammar/paradigms/{id}` | 2 | paradigm; its cells | PK `(ParadigmId, RowKey, ColumnKey)` prefix | < 1 ms |

**Chapters (C3.7)**, where N+1 and materialisation matter: Luke 1 has 80 verses and about 1,400 words. The design is two queries: verses of the chapter (`IX_Verses_BookId_Chapter_VerseNumber`), and **one** token query for the whole chapter (`t.Verse.BookId == b && t.Verse.Chapter == c`, ordered by `Verse.Ref`, `Position`), projected to the same flat `WordRow` (about 1,400 rows, about 5 ms), plus one word-list query for the distinct keys of the whole chapter. Words are grouped by verse in C#. Never one token query per verse (80 round trips), never `Include(v => v.Tokens).ThenInclude(...)`. Serialised response is about 480 KB before compression, about 90 KB after; `include=text` skips the token query.

**What is never loaded**: whole `Tokens` or `WordForms` tables, `SourceMorph`/`SourceStrong` (not in any website DTO), `CreatedAt`/`UpdatedAt`.

Database connections: the default Npgsql pool is enough. No compiled queries or second-level caches are needed at these sizes; the HTTP cache (304s) removes most repeat load.

---

## 9. Versioning and caching as code

### 9.1 What section 4 of the schema design requires, and where each piece is implemented once

| Requirement | Implemented in |
| --- | --- |
| `contentVersion` in every body | The response record's first constructor parameter; actions pass `ContentVersion` from the filter |
| `ETag` and `If-None-Match` → 304 with no database query | `[ContentCache]` action filter, before the action runs |
| `Cache-Control` defaults, `?v=` immutable | `[ContentCache]`, after the action |
| In-memory copy of `ContentReleases`/`ContentAreas` | `ContentSnapshotStore` singleton |
| `GET /api/v1/content/version` | `ContentVersionController`, from the snapshot |

### 9.2 `ContentSnapshotStore`

```csharp
public sealed class ContentSnapshot
{
    IReadOnlyDictionary<string, int> AreaVersions;  // text, vocabulary, grammar, all
    BookCatalog Books;                              // 27 books, aliases, chapter last verses, missing verses
    VerseIndex Verses;                              // 7,914 (Ref, BookId, Chapter, VerseNumber, TokenCount), sorted by Ref
    static ContentSnapshot Create(areaVersions, IEnumerable<BookRow>, IEnumerable<VerseIndexEntry>);  // no database
    int VersionOf(IEnumerable<string> areas);       // highest of the areas' versions
}
```

The time of the last re-check is kept by the store, not the snapshot.

- **Singleton**, registered by `AddContentApi`. `GetAsync(ct)` returns the current snapshot if it was checked less than `Content:SnapshotRefreshSeconds` ago (default 30); otherwise it re-checks.
- **Re-check** (behind a `SemaphoreSlim`, so one request does it and the others wait for the result): `SELECT "Id","Version" FROM "ContentAreas"` (4 rows). If the area versions are unchanged, only the re-check time moves. If it changed (or on first load): reload books (27 rows) and the verse index (`SELECT "Ref","BookId","Chapter","VerseNumber","TokenCount" FROM "Verses" ORDER BY "Ref"`, about 10 ms), build a new immutable snapshot and swap it in with one reference assignment. Requests in flight keep the snapshot they started with.
- **Empty database** (no `ContentAreas` rows): `GetAsync` returns `null`; the filter answers 503 `content-unavailable`.
- **Database down during a re-check**: keep serving the previous snapshot, log a warning, retry on the next request after 5 seconds. With no previous snapshot: 503.
- **`Invalidate()`**: sets the next re-check time to the past so the next request re-checks. C8's edit service calls it after committing; the 30-second re-check covers the seed command, other processes and a future second instance.
- Startup does not block on it; the first content request loads it.

### 9.3 `[ContentCache(params string[] areas)]`

An `IAsyncActionFilter` (attribute implementing `IFilterFactory`, so it resolves the store from DI), ordered before `[ApiController]`'s model-state filter. Its pure rules are `ContentCacheRules`. Properties: `Areas`, `Cacheable` (default `true`; `false` for random endpoints), `MaxAgeSeconds` (default 300; 60 for `content/version`).

Before the action:

1. `snapshot = await store.GetAsync()`; null → 503 `content-unavailable`.
2. `version = max(snapshot.AreaVersions[a] for a in Areas)`; store snapshot and version in `HttpContext.Items`.
3. If not `Cacheable`: set `Cache-Control: no-store`, run the action, stop.
4. `etag = W/"r{ShapeRevision}-{area}{version}-…"` (areas in the order declared), e.g. `W/"r1-text40-grammar12"`. `ShapeRevision` is a constant in `ContentApiShape.cs`, bumped by any pull request that changes a response shape.
5. If `If-None-Match` contains `etag` (weak comparison, list or `*`): return `304` with `ETag`, `Cache-Control` and `Vary: Accept-Encoding`, no body. The action, and therefore the database, is not touched.
6. If `v` is present and not an integer (digits only, fits an `int`, not repeated): 400 `invalid-parameter`.

After the action, for 2xx results:

- `ETag: etag`, `Vary: Accept-Encoding`.
- `Cache-Control: public, max-age=31536000, immutable` when `v` equals `version` (a 304 gets the same value); otherwise `public, max-age={MaxAgeSeconds}, stale-while-revalidate=86400`.

For 4xx and 5xx results: `Cache-Control: no-store`, no `ETag`.

Weak tags are used because compression changes the bytes. The tag is the same for every URL of an area at a version; HTTP caches key by URL, so that is correct.

### 9.4 What nginx needs

Nothing has to change in nginx for C3 to work; nginx is not edited by this work. Ask the server operator to confirm, for the `/api/` location:

1. `X-Forwarded-For` and `X-Forwarded-Proto` are set (`proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;`). The rate-limit partition and the existing auth limiter depend on it; without it every client shares one bucket.
2. `proxy_pass` has **no URI part** (`proxy_pass http://127.0.0.1:3034;`, not `…:3034/api/;`), so nginx passes the request path unchanged. Deck ids contain `%20`, encoded by the client as `%2520`; a URI part makes nginx decode and re-encode the path.
3. No `proxy_cache`, `expires` or `add_header Cache-Control` on `/api/`, so the API's caching headers reach clients. (An nginx micro-cache can come later if load ever needs it; the `ETag`s make it straightforward.)
4. `If-None-Match` and `ETag` are passed through (the default).
5. If nginx `gzip` is on for proxied responses, it skips responses that already have `Content-Encoding`; nothing to change. Brotli comes from the app.
6. Request line and header buffers allow at least 8 KB (the default), for long `exclude` lists.

---

## 10. Cross-cutting concerns

### 10.1 Response compression

`AddResponseCompression` with Brotli then gzip providers, both at `CompressionLevel.Fastest` (JSON of Greek still shrinks about 5:1; higher Brotli levels cost much more CPU for little gain), MIME types `application/json` and `application/problem+json`, `EnableForHttps = true`. It is applied only to `/api/v1` with `app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/api/v1"), b => b.UseResponseCompression())`. Content responses carry no secrets, so BREACH does not apply; auth responses, which carry tokens, are left uncompressed.

### 10.2 Rate limiting

A second policy beside the existing `auth` one, registered by `AddContentApi` through `services.Configure<RateLimiterOptions>`:

- **Policy `content`**: per-partition token bucket, `TokenLimit` 120 (burst), `TokensPerPeriod` 10 every second (600 a minute sustained), `QueueLimit` 0. Numbers from configuration: `RateLimiting:ContentPermitsPerMinute` (600) and `RateLimiting:ContentBurst` (120). The bucket adds whole tokens: `max(1, perMinute / 60)` per period, the period chosen to give the per-minute rate (5 a minute is 1 token every 12 seconds). One Parsing Practice verse is one or two requests, a Verb Practice batch is one, so a student never comes near it; it stops a scraper or a runaway agent loop.
- **Partition key**: `HttpContext.Connection.RemoteIpAddress` after `UseForwardedHeaders` (nginx on loopback is trusted by default, so this is the real client). IPv4: the address. IPv6: the /64 prefix (one household or phone gets a /64). No address: `"unknown"` (tests only).
- **429**: `OnRejected` writes, only for paths under `/api/v1`, `application/problem+json` with `type: "rate-limited"`, `status: 429`, `title: "Too many requests"`, `detail` naming the limit, header `Retry-After` from the lease's `RetryAfter` metadata (seconds, rounded up), `Cache-Control: no-store`. Other paths keep today's empty 429.
- The MCP server will call from one address on behalf of many students; M3 adds an exemption (a server key or its address) then. Not in C3.
- Bulk export (C3.10) gets its own policy: 10 an hour per partition.

### 10.3 CORS

Policy `PublicContent`: `AllowAnyOrigin()`, `WithMethods("GET")`, `AllowAnyHeader()`, `WithExposedHeaders("ETag", "Retry-After")`, `SetPreflightMaxAge(1 day)`, no credentials. Applied with `[EnableCors]` on `ContentControllerBase`; endpoint metadata takes precedence over the global `app.UseCors("AllowFrontend")`, which stays for auth and scores (C3.1 has a test for both).

Reason: native apps and a server-side MCP server do not need CORS at all, but browser-based clients will (an agent's web UI, a teacher's page, or the website itself if production ever serves the frontend from Netlify and the API from elsewhere during R1). Content is public and read-only, and `*` without credentials cannot leak a user's data. A constant `*` also means no `Vary: Origin`, which keeps caches simple.

### 10.4 Greek parameters

The website slices take no Greek input (references, ids and enumerations only). From C3.7 on, every Greek parameter (`forms?text=`, `tokens?form=`, `lemmas?text=`, `vocabulary/entries?text=`) goes through one helper, `GreekQuery.TryParse(raw, out GreekQuery q)`, which trims, rejects more than 64 characters or input with no Greek letter (400 `invalid-parameter`), and returns `Display` (`GreekText.Normalize`), `MatchKey` (`GreekText.MatchKey`) and `FoldKey` (`GreekText.FoldKey`). Queries compare only the keys, never the raw input. English parameters (`gloss`) are trimmed and limited to 64 characters.

### 10.5 Errors

For `/api/v1` only: `UseExceptionHandler` (500 → `internal-error`, never a stack trace) and the fallback route (404 `not-found` for GET to an unknown path, 405 `method-not-allowed` with `Allow: GET` for any other method). Every content error is written by `ContentProblems.WriteAsync` (as built, no `AddProblemDetails()`; see C3.1 divergence 2), with `Cache-Control: no-store`. `[ApiController]`'s automatic 400 is replaced, for content controllers, by an `InvalidModelStateResponseFactory` that emits `invalid-parameter`.

Body (`application/problem+json`):

```json
{
  "type": "verse-omitted",
  "title": "Verse not in this edition",
  "status": 404,
  "detail": "Matthew 17:21 is not part of the Statistical Restoration text.",
  "instance": "/api/v1/verses/40017021",
  "traceId": "00-…"
}
```

`type` is a bare slug (a valid relative URI reference), as section 5 of the schema design proposed; clients and agents switch on it. Extensions: `errors` (for `invalid-parameter`: parameter → messages), `filters` (for `no-matching-form`), `reference` (for reference errors).

Stable slugs:

| `type` | Status | When |
| --- | --- | --- |
| `invalid-parameter` | 400 | A query or path value fails validation (`errors` says which) |
| `invalid-reference` | 400 | A verse reference is malformed |
| `book-not-found` | 404 | Unknown book alias or id |
| `chapter-not-found` | 404 | Chapter beyond the book |
| `verse-not-found` | 404 | Verse beyond the chapter |
| `verse-omitted` | 404 | Verse number inside the chapter but absent from this edition |
| `no-matching-verse` | 404 | `verses/random` filters match nothing |
| `no-matching-form` | 404 | `forms/random` filters match nothing |
| `form-not-found`, `lemma-not-found` | 404 | C3.7, C3.8 |
| `deck-not-found` | 404 | Unknown deck id |
| `word-list-not-found` | 404 | Unknown word list id |
| `paradigm-not-found` | 404 | Unknown paradigm id |
| `not-found` | 404 | No endpoint at this path under `/api/v1` |
| `method-not-allowed` | 405 | Any method other than GET under `/api/v1` (`Allow: GET`) |
| `rate-limited` | 429 | 10.2 |
| `content-unavailable` | 503 | Content not seeded, or database unreachable with no snapshot |
| `internal-error` | 500 | Unhandled exception |

Slugs are never renamed; new ones may be added.

### 10.6 OpenAPI

Swagger UI stays Development-only, as today. From C3.7, a second Swashbuckle document, `content-v1`, containing only endpoints with `GroupName = "content-v1"`, is served in every environment at `/api/v1/openapi.json`, so native and MCP developers can generate clients. The existing document keeps the auth and score endpoints and stays Development-only. Not needed by the website, so not in the first slices; the `[ProducesResponseType]` attributes are written from C3.1 so the document is right when it is switched on.

### 10.7 JSON encoding of Greek

System.Text.Json's default encoder escapes every non-ASCII character (`"Βίβλος"`), which makes responses about six times larger before compression and unreadable to humans and agents. `AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All))` writes Greek, `˚`, `ʼ` and `｜` as UTF-8 while still escaping HTML-sensitive characters. This applies to the whole API; auth and score responses are ASCII, so they do not change.

---

## 11. Testing

### 11.1 Unit tests (no database), in the existing `LearnGreekAPI.Tests`

| What | How |
| --- | --- |
| `VerseReference` and book aliases | Table of inputs → result or slug, every row of 5.7; alias uniqueness |
| `LegacyParse` | Table of hand-built `Parsing` objects → exact expected strings, at least one per row of 5.2; article string key order and spacing from `jsonb`-ordered input |
| Compatibility predicates | The C# port of every check in 5.4 (`CompatibilityChecks.cs`, shared with the contract test), run over the hand-built parsings |
| `[ContentCache]` | As built: `ContentCacheRules` (`ETag`, `If-None-Match`, `v`, `Cache-Control`) as unit tests; the filter end to end in the integration tests (304 with no SQL command, 503, 400) |
| Query parameter parsing | Enumerations, repeatable and comma lists, `exclude` limits, `type`/`voice` expansion |
| Facet computation | Pure function from `(parsing columns, count)` rows to facets; checked against brute-force filtering |
| Random selection | `VerseIndex` filtering and exhaustion rules with a seeded `Random` |
| Rate-limit partition key | IPv4, IPv6 /64, missing address |

### 11.2 Endpoint tests against PostgreSQL: `LearnGreekAPI.IntegrationTests`

A test project in `learn-koine.sln` (created by C2), referencing the API project and `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory<Program>`; C3.1 adds `public partial class Program;`). As built: `ContentApiFactory` (the API in the Production environment on a given database, settings overridable per factory, SQL commands counted) and `ContentApiFixture` (the seeded database plus one shared factory, collection `ContentApiCollection`).

- **Connection**: environment variable `DIDAKEY_TEST_POSTGRES` (a server connection string with rights to create databases); default `Host=localhost;Port=5432;Username=postgres;Password=postgres`. If it cannot connect, the fixture fails with a message giving the one-line Docker command (`docker run -d -p 5432:5432 -e POSTGRES_PASSWORD=postgres postgres:16`). No silent skipping: skipped tests rot.
- **Seed: the full real seed, once.** A collection fixture computes a hash of the migrations' ids, `SR-usfm/` and the C2 seed input files, and uses the database `didakey_test_<first 12 hex of hash>`. If it exists and carries that hash (`COMMENT ON DATABASE`), it is reused; otherwise it is created, migrated, and seeded by calling the C2 seed as a library (`ContentSeeder.SeedAsync(connectionString, sourceRoot)`; C2 is asked to expose this beside the `--seed-content` command). A PostgreSQL advisory lock around creation lets two local runs share it safely. Content endpoints are read-only, so all tests share one seeded database and run in parallel.
  - Why the full seed rather than a small fixture: the seed already runs in seconds; a fixture subset would need the seed to support partial books and a second set of expected values; and the `legacyParse` contract is only meaningful over all about 1,100 parsings and 137,361 tokens.
  - Expected time: first run about 30–60 seconds (migrate + seed + tests), reruns with an unchanged hash about 10 seconds. In CI always a first run.
- **Host configuration** in the factory: the test connection string, a test JWT key, `RateLimiting:ContentPermitsPerMinute` raised to 100,000 except in the one test class that checks 429 (its own factory with a limit of 5).
- **Command counting**: an EF `DbCommandInterceptor` registered in the factory counts SQL commands per request, for the "no query" and "exactly 3 queries" checks.
- Old `didakey_test_*` databases are dropped by hand (`dropdb`); the README of the test project says so.

### 11.3 The `legacyParse` contract test

In C3.2, in the integration project:

1. For every row of `Parsings`: `LegacyParse.Describe` is non-empty, uses only words allowed for that parsing (5.4, "Words to avoid"), and every predicate W1–W5, S1, A1–A5, P1–P3, G1–G4, V1–V8, D1–D2 holds.
2. For every token (one streamed query over 137,361 rows, about 3 seconds): the word as the verse endpoint would build it satisfies the same predicates, and for articles the predicates hold against `acceptedParsing`. Tokens whose article, preposition or conjunction has no list item are collected and printed; the test fails if there are more than a threshold set when C3.2 first runs (start at the observed count, so the number can only go down).
3. A golden file `legacy-parse-golden.json` with about 30 hand-checked words (reference, position, expected `legacyParse`), covering each part of speech, a vocative, a deponent participle, a second aorist with secondary endings, a possessive, a lenient article and an elided preposition (`διʼ`).

In C4, the frontend adds the mirror test: a Vitest file runs the real grid predicates (extracted into a small pure module as part of C4) over a recorded API response for a few verses.

### 11.4 What CI needs (done by C2: both workflows already start `postgres:16` and set `DIDAKEY_TEST_POSTGRES`)

`.github/workflows/ci.yml`, job `backend`:

```yaml
    services:
      postgres:
        image: postgres:16
        env:
          POSTGRES_PASSWORD: postgres
        ports: ["5432:5432"]
        options: >-
          --health-cmd pg_isready --health-interval 5s --health-timeout 5s --health-retries 10
    env:
      DIDAKEY_TEST_POSTGRES: Host=localhost;Port=5432;Username=postgres;Password=postgres
```

The existing `dotnet test learn-koine.sln` step then runs both test projects. Expected extra time: about 1 minute (service start about 10 s, migrate and seed, tests).

**`.github/workflows/deploy.yml` also runs the backend tests** before shipping, so it needs the same service and variable, or the deploy will fail once the integration project exists. Same change, same pull request.

Locally, `CLAUDE.md`'s `dotnet test learn-koine.sln` then needs a PostgreSQL 16 (the one used for development, or the Docker one-liner above). For a quick loop without a database: `dotnet test learn-koine/backend/LearnGreekAPI.Tests`.

---

## 12. Frontend client outline (C4 to C6)

Outline only; C4 writes it. `learn-koine/src/api/contentApi.js`, beside `config.js` and `verseScoreApi.js`.

```js
// URLs: `${API_BASE_URL}/v1/...` (API_BASE_URL already ends in /api).
export const contentApi = {
  getBooks(),                                   // memoised for the page session
  getVerse(ref, { include = "words", signal }), // ref: 8-digit or "Matt.1.1"
  getRandomVerse({ books, exclude, signal }),   // never memoised
  getWordList(id),                              // memoised: "prepositions", "conjunctions", "articles"
  getDecks(),                                   // memoised
  getDeckEntries(deckId),                       // memoised per deck; encodeURIComponent(deckId)
  getRandomForms(filters, { count = 10, exclude }),
  getFormFacets(filters),                       // memoised per filter key
  getParadigms({ includeCells = true }),        // memoised
};
export class ContentApiError extends Error { /* status, type, title, detail, retryAfter, errors */ }
```

- **One `request(path, params)`** builds the URL (repeatable parameters as repeated keys, values sorted so equal queries share a cache entry), calls `fetch` with no `Authorization` header and default cache mode, and parses JSON. Non-2xx with `application/problem+json` → `ContentApiError` with the problem's fields; network failure → `ContentApiError` with `type: "network-error"`.
- **Browser caching**: rely on the HTTP cache (`max-age=300`, then `ETag` revalidation, which costs the server no query). No `localStorage` copies; no `?v=`. On top, a module-level `Map` of promises memoises the small reference responses (books, word lists, decks, deck entries, paradigms) for the life of the page and de-duplicates concurrent calls. A failed promise is removed from the map so the next call retries.
- **Errors in the UI**: one small `useContentRequest` pattern or a shared error component: "Couldn't load this verse. Retry". For `rate-limited`, wait `retryAfter` seconds before allowing retry. `verse-not-found`/`verse-omitted` from a pasted URL → show the message and offer a random verse.
- **Prefetch next verse (C4)**: after a verse renders, start the next request and keep its promise in a ref: in sequential mode `getVerse(verse.nextRef)` (HTTP-cacheable, so even an abandoned prefetch is not wasted); in random mode `getRandomVerse({ exclude: recentRefs })`, which is `no-store`, so the promise itself is the cache. "Next" awaits the stored promise. Keep `recentRefs` (last 50) in memory.
- **Verse → existing component props (C4)**: Redux keeps the verse object from the API (not a text string). `Verse.jsx` maps `verse.words` instead of `arrayIffy(text)`; each `Word` displays `prefix + text + suffix`; `Word.jsx`, `scoreVerse` and `wordSlice.setWord` take `toLegacyWord(apiWord)` = `{ word: text, parse: legacyParse, gNum: lemma.strong, gloss, partOfSpeech: parsing.description.split(", ")[0], quizGloss, acceptedParsing }` (5.3). `scoreVerse` takes words instead of strings and stops calling `parseWord`. `PickVerse` builds menus from `getBooks()` (`chapterLastVerses`, skipping `missingVerses`) and uses `previousRef`/`nextRef`; URLs keep their `/parsing-verse/Matthew-1-1` form, mapped through the books list. Preposition and conjunction grids compare with `quizGloss`.
- **Vocabulary (C5)**: categories come from `getDecks()`; a deck's words from `getDeckEntries(id)` when it is opened. Saved progress normalisation becomes lazy: a deck's stored `learned` list is filtered against its entries when that deck is first opened, and unopened decks' stored progress is left untouched (today all 30 are normalised at load, which would mean 30 requests). Card back: `gloss`, `frequency` (now a number), `bookFrequency`.
- **Verb Practice (C6)**: a queue of forms from `getRandomForms(filters, { count: 10, exclude: lastSeen200 })`; refill when 3 remain; discard the queue when filters change. Menu choices greyed out from `getFormFacets(filters)`; `excludeIgnored: true` → clear `lastSeen`. The gloss shown is `form.gloss`. `VerbGrid` keeps using `legacyParse` until the structured follow-up.
- **Paradigms (C9)**: `HelpTool` renders `getParadigms()` cells, styling segments by `type` (`augment`, `reduplication`, `stem`, `ending`) with today's three styles.
- **Abort**: pass an `AbortSignal` from effects so leaving a page cancels in-flight requests; aborts are not shown as errors.

---

## 13. Open questions for the owner

1. **Vocative words in Parsing Practice.** With in-context grading, a vocative noun, adjective or participle is graded as vocative only. Today's grids show a vocative marker but it cannot be clicked (`ArticleGrid` and `VerbGrid` give it no click handler), and "nominative" is now wrong for it (today the old "Vocative or nominative" descriptions accepted it). So students cannot score the case of a vocative word. **Recommendation:** in C4, make the vocative marker a clickable case choice in both grids (a small frontend change). The alternative, keeping it unclickable, leaves those words one point short forever.
2. **Answers are in the public responses.** Verse and form responses carry the full parsing (that is what lets the website grade without a round trip). Any client, including a student's agent, can read the answers. **Recommendation:** accept this for the content API (it is reference data, and the website needs it) and treat "DidaKey checks the answer" as a separate set of endpoints when M1 decides how agents are quizzed (already an open decision under M). No change to C3.

The rest of the choices in this document are made with their reasons and do not need a decision.

---

## 14. Noticed in passing

Not part of C3; listed so they can become plan items if wanted.

- `scoreVerse` gives 0 points to reflexive, possessive, interrogative and indefinite pronouns (no key matches them), while other pronouns score 3. Preserved by `legacyParse`.
- `Word.jsx` treats Hebrew transliterations as automatically correct but not Aramaic ones, so an Aramaic word can only be marked wrong.
- `VerbGrid` accepts "perfect" as the tense of a pluperfect (substring match; only imperfect is special-cased). Preserved by `legacyParse`; goes away when the grid reads `parsing.tense`.
- Today's verse menus come from `chapterVerseIndex` (highest verse numbers), so the omitted verses (Matthew 17:21 and 17 others) are offered and their text is `undefined`. Fixed by `missingVerses` in C4.
- `wordSlice.setWord` re-reads `wordUsages` by the word it was given, so it throws for any word not in the old lexicon; C4 must remove that read (5.3).
