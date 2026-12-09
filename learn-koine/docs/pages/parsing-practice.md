# Parsing practice

Parsing Practice presents a New Testament verse and lets the learner identify the grammatical category of its words, then work through the relevant form choices. The activity supports reading and translation practice by keeping words in verse context.

## Learner flow

1. The page starts with a random verse or loads a verse encoded in the URL (`/parsing-verse/Matthew-1-1`; the app writes `/parsing-verse/Matthew-01-01`). While it loads, "Loading verse…" is shown. If the address names a verse that does not exist or that this edition omits (Matthew 17:21), the page says so and offers a random verse.
2. The learner can choose a book, chapter, and verse, or move to a neighboring verse.
3. Selecting a word opens its parsing choices. Answers are graded against the word's parsing in this verse; articles accept any case, number and gender their form can have. A word that is vocative in context shows a vocative marker, which is its case choice. The broad category choice determines which practice grid is shown (for example, articles, pronouns, verbs, or prepositions).
4. The learner selects grammatical features in that grid and checks the parse.
5. The page tracks the session score and best score for the verse. Correctly parsed words remain marked in the current verse session.

The interface helps learners work out a verse; it does not produce a translation for them.

## Main code paths

All content comes from the public content API (`/api/v1`, plan item C4; [design](../design/content-api.md), sections 4 and 12). Nothing on this page reads the bundled files in `src/greek_text/`, and there is no fallback to them: if the API is down the page shows "Couldn't load this verse" with a retry, and before the content database is seeded (`503 content-unavailable`, as on a new staging database) it says the Greek text is not available yet. A build of this page must not go to production (frontend-only hosting) until production has the API.

- [`src/api/contentApi.js`](../../src/api/contentApi.js) is the API client: `getBooks`, `getVerse`, `getRandomVerse` (with recently seen verses in `exclude`), `getWordList`; errors are `ContentApiError` with the API's problem `type`.
- [`src/ParsingPractice/Verse.jsx`](../../src/ParsingPractice/Verse.jsx) reads the verse from the address bar, renders its words, selects the active parsing grid, and coordinates page state. [`useVerseLoader.js`](../../src/ParsingPractice/useVerseLoader.js) loads verses (one request at a time) and prefetches the next verse, or another random one after a random verse; [`VerseStatus.jsx`](../../src/ParsingPractice/VerseStatus.jsx) shows the loading and error states (a rate-limited retry waits for the server's `Retry-After`).
- [`src/ParsingPractice/PickVerse.jsx`](../../src/ParsingPractice/PickVerse.jsx) builds the book, chapter and verse menus from the API's books list (skipping omitted verses) and moves to the verse's `previousRef`/`nextRef`, across chapters, books and omitted verses.
- [`src/ParsingPractice/Word.jsx`](../../src/ParsingPractice/Word.jsx) shows a word with its punctuation and handles its broad part-of-speech choice.
- [`src/ParsingPractice/legacyWord.js`](../../src/ParsingPractice/legacyWord.js) turns an API word into the shape the grids use (`toLegacyWord`: `parse` is the word's `legacyParse`, plus `quizGloss` and `acceptedParsing`).
- [`src/ParsingPractice/gradeAnswers.js`](../../src/ParsingPractice/gradeAnswers.js) holds every answer check the grids make, as pure functions; `gradeAnswers.mirror.test.js` runs them over recorded API responses in `src/test/fixtures/content-api/`.
- `src/ParsingPractice/*Grid.jsx` files implement the category-specific answer choices; `VerbGrid.jsx` is shared with Verb Practice. The preposition and conjunction quizzes take the right answer from the word's `quizGloss` and the distractors from the API's word lists ([`useWordListGlosses.js`](../../src/ParsingPractice/useWordListGlosses.js)).
- [`src/ParsingPractice/CheckWord.jsx`](../../src/ParsingPractice/CheckWord.jsx) hosts the active grid and the Random Verse button.
- [`src/features/verseSlice.js`](../../src/features/verseSlice.js) (the API verse), [`src/features/wordSlice.js`](../../src/features/wordSlice.js) (the selected word), and [`src/features/scoreSlice.js`](../../src/features/scoreSlice.js) hold shared verse, selected-word, and score state.

## State and saved progress

The selected verse and selected word are in Redux. Per-word correctness and selected broad category are held in `Verse.jsx` local state and reset when the verse changes; the current score also starts again at 0 for each verse. Scores are kept per 8-digit verse reference (`40001001`), the same keys as before the API. The current and best scores are displayed by [`src/ParsingPractice/ScoreBoard.jsx`](../../src/ParsingPractice/ScoreBoard.jsx). Guest resume location and the optional deponent-verb setting are stored in browser local storage. Guest high scores are local; authenticated score calls use [`src/api/verseScoreApi.js`](../../src/api/verseScoreApi.js) when authentication is enabled.

## Settings

The shared sidebar in [`src/Menu.jsx`](../../src/Menu.jsx) exposes an advanced option for deponent verbs. The setting affects the verb parsing grid and is saved for guests. Check `VerbGrid.jsx` and its callers before changing how this option affects accepted answers.

## Related guides

- [Product purpose](../product-purpose.md)
- [Learning terms and purpose requirements](../business-rules.md)
- [App map](../app-map.md)
