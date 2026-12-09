import { wordUsages } from "./greek_text/greekLexiconObject";
import { parseWord } from "./greek_text/parseLexicon";
import {
  getOrSetHighScore,
  removeHighscore,
  scoreDirectory,
  scoreVerse,
  scoringFunction,
  setNewHighScore,
} from "./utils";

// Auth is off by default, so these exercise the guest (localStorage) path.

// scoreVerse takes the verse's words (toLegacyWord shape, or anything with a
// `parse` string) since C4; it no longer looks words up in the bundled lexicon.
describe("scoreVerse", () => {
  const nounParse = "N-NSM｜Noun, nominative, singular, masculine";
  const articleParse =
    '{"case":["genitive"],"number":"singular","gender":["masculine","neuter"]} definite article';

  it("scores nothing for an empty verse or a word with no parse", () => {
    expect(scoreVerse([])).toBe(0);
    expect(scoreVerse([{ word: "notgreek", parse: "" }])).toBe(0);
    expect(scoreVerse([{ word: "notgreek" }])).toBe(0);
  });

  it("adds the worth of each part of speech", () => {
    const article = scoreVerse([{ parse: articleParse }]);
    const noun = scoreVerse([{ parse: nounParse }]);
    expect(article).toBe(scoreDirectory["definite article"]);
    expect(noun).toBe(scoreDirectory.Noun);
    expect(scoreVerse([{ parse: articleParse }, { parse: nounParse }])).toBe(
      article + noun,
    );
  });

  it("scores conjunctions their configured points", () => {
    expect(scoreVerse([{ parse: "CONJ｜Conjunction" }])).toBe(
      scoreDirectory.Conjunction,
    );
    expect(scoreDirectory.Conjunction).toBeGreaterThan(0);
  });

  it("gives participles and infinitives the Verb points too", () => {
    expect(
      scoreVerse([{ parse: "V-PAP-NSM｜Verb, present, active, Participle, nominative, singular, masculine" }]),
    ).toBe(scoreDirectory.Verb + scoreDirectory.Participle);
    expect(scoreVerse([{ parse: "V-AAN｜Verb, aorist, active, Infinitive" }])).toBe(
      scoreDirectory.Verb + scoreDirectory.Infinitive,
    );
  });

  // Keys match parse descriptions by case-sensitive substring, so a misspelt
  // key silently scores 0. Every key must match a real lexicon description
  // (the bundled lexicon, still used by Verb Practice).
  const descriptions = Object.keys(wordUsages).map((w) => parseWord(w).parse);
  it.each(Object.keys(scoreDirectory))(
    "key %j matches at least one lexicon description",
    (key) => {
      expect(descriptions.some((d) => d.includes(key))).toBe(true);
    },
  );
});

describe("guest high scores", () => {
  it("defaults to 0", async () => {
    expect(await getOrSetHighScore("John 1:1")).toBe(0);
  });

  it("only replaces a score with a higher one", async () => {
    await setNewHighScore("John 1:1", 10);
    await setNewHighScore("John 1:1", 4);
    expect(await getOrSetHighScore("John 1:1")).toBe(10);
    await setNewHighScore("John 1:1", 12);
    expect(await getOrSetHighScore("John 1:1")).toBe(12);
  });

  it("removes a score without touching others", async () => {
    await setNewHighScore("John 1:1", 10);
    await setNewHighScore("John 1:2", 7);
    await removeHighscore("John 1:1");
    expect(await getOrSetHighScore("John 1:1")).toBe(0);
    expect(await getOrSetHighScore("John 1:2")).toBe(7);
  });

  it("survives corrupted storage", async () => {
    vi.spyOn(console, "error").mockImplementation(() => {});
    localStorage.setItem("didakey.guestHighScores", "{not json");
    expect(await getOrSetHighScore("John 1:1")).toBe(0);
    vi.restoreAllMocks();
  });
});

describe("scoringFunction", () => {
  const score = { currentScore: 10, correctWorth: 3, wrongWorth: 2 };

  it("adds for a correct choice and records the high score", async () => {
    expect(await scoringFunction(score, "correct", "John 1:1")).toBe(13);
    expect(await getOrSetHighScore("John 1:1")).toBe(13);
  });

  it("subtracts for a wrong choice", async () => {
    expect(await scoringFunction(score, "wrong", "John 1:1")).toBe(8);
    expect(await getOrSetHighScore("John 1:1")).toBe(0);
  });
});
