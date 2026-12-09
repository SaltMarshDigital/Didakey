# Recorded content API responses

Real responses from the content API (`/api/v1`, plan item C3) on a database
seeded with `--seed-content` (C2 seed, content version 1), recorded for the
Parsing Practice tests (plan item C4):

- `verse-<osisRef>.json`: `GET /api/v1/verses/<osisRef>`
- `books.json`: `GET /api/v1/books`
- `word-list-<id>.json`: `GET /api/v1/grammar/word-lists/<id>`

What each verse covers (see `gradeAnswers.mirror.test.js`): Matthew 1:1
(nouns), John 1:5 (article `τὸ` with two accepted cases, preposition,
conjunction, personal pronoun, finite verbs), Matthew 8:2 (vocative noun,
participles, infinitive, deponent verb, interjection), Matthew 11:26 (vocative
noun with an article that the list keeps nominative), Matthew 17:20 (next verse
skips the omitted 17:21), Romans 15:4 (possessive and correlative pronouns).

To record again, with the API running on port 5092:

```bash
curl -s localhost:5092/api/v1/verses/John.1.5 | python3 -m json.tool --no-ensure-ascii > verse-John.1.5.json
```
