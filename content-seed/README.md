# Content seed inputs

This folder holds the Greek content that the frontend bundles today, exported to plain JSON so the .NET seed command (plan item C2, design `learn-koine/docs/design/content-schema.md` section 6) can read it. Together with `SR-usfm/` (verses, words, lemmas, morphology) these files are the complete input for seeding the content tables.

| File | Source in `learn-koine/` | Records |
| --- | --- | --- |
| `word-usages.json` | `src/greek_text/greekLexiconObject.js` (`wordUsages`) | 19,393 |
| `vocabulary.json` | `src/greek_text/vocabularyWords.js` (`vocabListRaw`) | 5,411 |
| `word-lists.json` | `src/greek_text/greek{Articles,Pronouns,Prepositions,Conjunctions,Adverbs,Interjections}.js` | 6 lists, 929 items |
| `paradigms.json` | `src/HelpTool.jsx` (verb paradigm objects) | 23 tables, 138 cells |
| `books.json` | `src/ParsingPractice/PickVerse.jsx` (`newTestament`), `src/ParsingPractice/PassageNumber.jsx` (`books`), `SR-usfm/*.usfm` (`\id`) | 27 |
| `REPORT.md` | generated with the JSON | counts, NFC changes, every flagged record |

## Faithful export, not cleanup

The JSON records what the app ships, value for value. The only change is that **every string (values and object keys) is in Unicode NFC**. Typos, stray whitespace, duplicates and broken lines are kept and marked with an `issues` array; the seed command decides what to repair (design section 6.2). `REPORT.md` lists every flagged record and compares the counts with design section 1.1.

## Regenerating

From `learn-koine/`:

```bash
npm run export:content-seed
```

The script (`learn-koine/scripts/exportContentSeed.mjs`, helpers in `learn-koine/scripts/contentSeed/`) loads the modules through Vite's SSR loader, writes the five JSON files and `REPORT.md`, and prints the report. Output is deterministic (source order, 2-space JSON, trailing newline, no timestamps): running it again on unchanged sources leaves `git status` clean.

**After plan item C7 deletes the bundled modules (`src/greek_text/`, the paradigm objects in `HelpTool.jsx`, `newTestament`, `books`), the script can no longer run. From then on these committed JSON files are the source for seeding.** Do not delete them, and correct content in the database (with edit history), not here.

## Conventions for every file

- UTF-8, NFC, 2-space indentation, trailing newline.
- Top level is an object with `formatVersion` (integer, currently `1`; bumped on any breaking shape change) and a `source` description; record arrays keep source order.
- Absent source values are JSON `null`, never omitted, except the optional fields marked "optional" below.
- `issues` (optional): present only when a record has a problem. An array of `{ "code": string, "detail": string }`. `code` is a stable kebab-case value listed per file below; `detail` is human-readable and may change.

## `word-usages.json`

```json
{
  "formatVersion": 1,
  "source": "learn-koine/src/greek_text/greekLexiconObject.js (export wordUsages)",
  "count": 19393,
  "entries": [ ... ]
}
```

One entry per `wordUsages` key, in source order.

| Field | Type | Meaning |
| --- | --- | --- |
| `form` | string | The key, the surface spelling exactly as in the source (capitalised and elided forms included). Unique. |
| `code` | string \| null | Part of `parse` before the full-width bar `｜` (U+FF5C), e.g. `V-2AAN`. Not trimmed. `null` only when `parse` does not split (issue `parse-split`). |
| `description` | string \| null | Part of `parse` after the bar, not trimmed. `code + "｜" + description` equals the source `parse` exactly (the script checks this), so the seed can rebuild `legacyParse`. |
| `gn` | string \| null | The source `GN` (STEPBible Strong's number, `G2`, sometimes zero-padded `G0197`). |
| `gloss` | string \| null | The source `gloss`, untrimmed. `null` when the entry has no gloss. |
| `parse` | string \| null | Optional: the raw `parse`, present only with issue `parse-split`. |
| `extra` | object | Optional: any source field other than `parse`, `GN`, `gloss` (none today). |
| `duplicatePositions` | int[] | Optional: with issue `duplicate-form-after-nfc`, the 1-based positions of all entries whose `form` is equal after NFC (none today). |
| `issues` | array | Optional. Codes: `parse-split`, `parse-whitespace` (code or description has outer whitespace), `missing-gn`, `missing-gloss`, `gloss-whitespace`, `extra-fields`, `duplicate-form-after-nfc`. |

Example:

```json
{
  "form": "Ἀαρών",
  "code": "N-NSM-P",
  "description": "Noun, nominative, singular, masculine, Person",
  "gn": "G2",
  "gloss": "Aaron"
}
```

Flagged example:

```json
{
  "form": "ἀκριβέστερον",
  "code": "ADV",
  "description": "Adverb or Adverb and particle combined",
  "gn": "G0197",
  "gloss": null,
  "issues": [{ "code": "missing-gloss", "detail": "entry has no gloss field" }]
}
```

## `vocabulary.json`

```json
{ "formatVersion": 1, "source": "...", "count": 5411, "entries": [ ... ] }
```

One entry per line of the tab-separated `vocabListRaw` list, in source order, **including** both lines of every duplicate headword and the malformed line.

| Field | Type | Meaning |
| --- | --- | --- |
| `sortOrder` | int | 1-based position in the list (becomes `VocabularyEntries.SortOrder`). |
| `line` | int | Line number in `vocabularyWords.js` (`sortOrder + 2` today). |
| `headword` | string | First tab field, exactly as in the source (NFC). Saved deck progress refers to this string. |
| `gloss` | string \| null | Second tab field, untrimmed (`"the "`). `null` if the line has no tab. |
| `frequency` | int \| null | Third tab field as a number. `null` when the field is missing or not all digits. |
| `raw` | string | Optional: the whole source line, present only when the line has an issue other than a duplicate. |
| `duplicateLines` | int[] | Optional: for duplicate headwords, the `line` of every occurrence, ascending. The app today uses the **last** one (`vocabListObj[headword] = …` overwrites); design 6.2 says the seed keeps the first. |
| `issues` | array | Optional. Codes: `malformed-line` (not exactly 3 tab fields), `bad-frequency`, `carriage-return`, `duplicate-headword` (same source string), `duplicate-headword-after-nfc` (different source strings that are equal after NFC; none today). |

Example:

```json
{ "sortOrder": 1, "line": 3, "headword": "ὁ, ἡ, τό", "gloss": "the ", "frequency": 19889 }
```

The malformed line (design 1.5; the seed repairs it to gloss `they have, hold`, frequency 708):

```json
{
  "sortOrder": 37,
  "line": 39,
  "headword": "ἔχουσιν",
  "gloss": "they have, hold 708",
  "frequency": null,
  "raw": "ἔχουσιν\tthey have, hold 708",
  "issues": [{ "code": "malformed-line", "detail": "expected 3 tab-separated fields, found 2" }]
}
```

A duplicate:

```json
{
  "sortOrder": 121,
  "line": 123,
  "headword": "ἐσθίω",
  "gloss": "to eat",
  "frequency": 157,
  "duplicateLines": [123, 4229],
  "issues": [{ "code": "duplicate-headword", "detail": "headword occurs on lines 123, 4229; the app uses line 4229" }]
}
```

## `word-lists.json`

```json
{ "formatVersion": 1, "lists": [ { "id": "articles", ... }, ... ] }
```

Six lists, in this order: `articles`, `pronouns`, `prepositions`, `conjunctions`, `adverbs`, `interjections`.

List fields:

| Field | Type | Meaning |
| --- | --- | --- |
| `id` | string | `WordLists.Id` slug. |
| `source` | string | Source file and export name. |
| `valueType` | `"object"` \| `"string"` | Type of every item's `value` in this list. |
| `count` | int | Number of items. |
| `items` | array | In source key order. |

Item fields:

| Field | Type | Meaning |
| --- | --- | --- |
| `sortOrder` | int | 1-based position in the source object. |
| `form` | string | The source key (`Διὰ`, `διʼ`). |
| `value` | string \| object | The source value, unchanged apart from NFC. |
| `issues` | array | Optional. Code: `duplicate-form-after-nfc` (none today). |

`value` per list (all fields kept as in the source, including their typos):

| List | `value` |
| --- | --- |
| `articles` | `{ "case": string[], "number": string, "gender": string[] }` |
| `pronouns` | `{ "parse": string, "gloss": string }` (`parse` is `code｜description`, unsplit) |
| `prepositions`, `conjunctions` | the quiz gloss string |
| `adverbs`, `interjections` | `{ "parse": string, "gloss": string, "GN": string }` |

Examples:

```json
{ "sortOrder": 1, "form": "ὁ", "value": { "case": ["nominative"], "number": "singular", "gender": ["masculine"] } }
{ "sortOrder": 1, "form": "ἀλλήλοις", "value": { "parse": "C-DPN｜reCiprocal pronoun, dative, plural, neuter", "gloss": "one another" } }
{ "sortOrder": 1, "form": "Διὰ", "value": "through/because of" }
{ "sortOrder": 1, "form": "ἁγνῶς", "value": { "parse": "ADV｜Adverb or Adverb and particle combined", "gloss": "purely", "GN": "G55" } }
```

## `paradigms.json`

```json
{ "formatVersion": 1, "source": "...", "count": 23, "cellCount": 138, "paradigms": [ ... ] }
```

Tables in the order the Tips tab shows them.

| Field | Type | Meaning |
| --- | --- | --- |
| `id` | string | Slug of `name`: `present-middle-passive-indicative`, `second-aorist-active-indicative`. Unique. |
| `sourceIdentifier` | string | The constant in `HelpTool.jsx`: `presentMiddlePassiveIndicative`. |
| `name` | string | As shown: `Present Middle/Passive Indicative`. |
| `kind` | `"verb"` | All tables today. |
| `tense` | string \| null | `present`, `imperfect`, `future`, `aorist`, `perfect`, `pluperfect`, read from `name`. |
| `isSecondForm` | bool | `true` for names starting `Second`. |
| `voice` | string \| null | `active`, `middle`, `passive`, `middle-passive` (for `Middle/Passive`). |
| `mood` | string \| null | `indicative`, `subjunctive`, `imperative`. |
| `rowAxis`, `columnAxis` | string | `person`, `number`. |
| `sortOrder` | int | 1-based position in `HelpTabs`. |
| `cells` | array | Six cells, in the order the source object lists them. |

The example lemma is not in the source: the tables show λύω, except the two `second-aorist-*` tables, which show forms of λαμβάνω (ἔλαβον). The seed sets `ExampleLemma` itself.

Cell fields:

| Field | Type | Meaning |
| --- | --- | --- |
| `rowKey` | `"first"` \| `"second"` \| `"third"` | Person. |
| `columnKey` | `"singular"` \| `"plural"` | Number. |
| `sourceKey` | string | `firstSingular` … `thirdPlural`. |
| `form` | string | Plain text of the cell: the segments joined, e.g. `ἔλυσα`; `"—"` for a blank cell. |
| `isBlank` | bool | `true` for the six `—` cells (first person of the imperatives). Their `segments` is `[]`. |
| `segments` | array | Ordered `{ "type": string, "text": string }`; joined texts equal `form`. |

Segment types come from the style constants in `HelpTool.jsx`: `<i style={augmentStyle}>` → `augment`, `<i style={reduplicationStyle}>` → `reduplication`, `<b style={endingStyle}>` → `ending`, unstyled text → `stem`. Boundaries are kept as styled, even where inconsistent (see `REPORT.md`).

Example (one table, two of its six cells):

```json
{
  "id": "aorist-active-indicative",
  "sourceIdentifier": "aoristActiveIndicative",
  "name": "Aorist Active Indicative",
  "kind": "verb",
  "tense": "aorist",
  "isSecondForm": false,
  "voice": "active",
  "mood": "indicative",
  "rowAxis": "person",
  "columnAxis": "number",
  "sortOrder": 6,
  "cells": [
    {
      "rowKey": "first",
      "columnKey": "singular",
      "sourceKey": "firstSingular",
      "form": "ἔλυσα",
      "isBlank": false,
      "segments": [
        { "type": "augment", "text": "ἔ" },
        { "type": "stem", "text": "λυ" },
        { "type": "ending", "text": "σα" }
      ]
    },
    {
      "rowKey": "second",
      "columnKey": "singular",
      "sourceKey": "secondSingular",
      "form": "ἔλυσας",
      "isBlank": false,
      "segments": [
        { "type": "augment", "text": "ἔ" },
        { "type": "stem", "text": "λυ" },
        { "type": "ending", "text": "σας" }
      ]
    }
  ]
}
```

A blank cell: `{ "rowKey": "first", "columnKey": "singular", "sourceKey": "firstSingular", "form": "—", "isBlank": true, "segments": [] }`.

## `books.json`

```json
{ "formatVersion": 1, "source": "...", "count": 27, "books": [ ... ] }
```

Books ordered by `id`.

| Field | Type | Meaning |
| --- | --- | --- |
| `id` | int | Legacy code from `newTestament`: 40 = Matthew … 66 = Revelation. Becomes `Books.Id`. |
| `usfmCode` | string | Book id from the `\id` line of the matching `SR-usfm/` file: `MAT`, `MRK`, `1CO`, … Map USFM data by this, never by file number (files are numbered 41–67). |
| `usfmFile` | string | That file's name, for traceability. |
| `name` | string | English name, the `newTestament` key: `Matthew`, `1 Corinthians`. |
| `greekShortTitle` | string | `PassageNumber` `books[id - 40]`: `Μαθθαῖον`, `Κορινθίους ά`. |
| `sortOrder` | int | 1–27. |
| `chapterVerseCounts` | int[] | `newTestament[name].chapterVerseIndex`: the highest verse number of each chapter as the app knows it. Not a count of verses that exist (verse numbers such as Matthew 17:21 have no text), and 5 chapters differ from the USFM (see `REPORT.md`). The seed derives verse counts from the USFM; this array records what the app uses today. |

Example:

```json
{
  "id": 40,
  "usfmCode": "MAT",
  "usfmFile": "41-MAT.usfm",
  "name": "Matthew",
  "greekShortTitle": "Μαθθαῖον",
  "sortOrder": 1,
  "chapterVerseCounts": [25, 23, 17, 25, 48, 34, 29, 34, 38, 42, 30, 50, 58, 36, 39, 28, 27, 35, 30, 34, 46, 46, 39, 51, 46, 75, 66, 20]
}
```

The full Greek title (`\h`) is not exported here; the seed reads it from the USFM.
