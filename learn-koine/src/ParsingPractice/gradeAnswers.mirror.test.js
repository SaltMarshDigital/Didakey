// The frontend mirror of the API's legacyParse contract test
// (docs/design/content-api.md, 11.3): the real grid predicates run over
// recorded API responses, and each word gets the answers a learner should be
// able to score.
import john15 from "../test/fixtures/content-api/verse-John.1.5.json";
import matt11 from "../test/fixtures/content-api/verse-Matt.1.1.json";
import matt82 from "../test/fixtures/content-api/verse-Matt.8.2.json";
import matt1126 from "../test/fixtures/content-api/verse-Matt.11.26.json";
import rom154 from "../test/fixtures/content-api/verse-Rom.15.4.json";
import prepositions from "../test/fixtures/content-api/word-list-prepositions.json";
import conjunctions from "../test/fixtures/content-api/word-list-conjunctions.json";
import { toLegacyWord } from "./legacyWord";
import {
  CASES,
  GENDERS,
  NUMBERS,
  PERSONS,
  hasPersonAttribute,
  hasSecondaryEnding,
  isAdverbWord,
  isAutoCorrectWord,
  isCaseGridChoiceCorrect,
  isConjunctionWord,
  isParticleWord,
  isPrepositionWord,
  isPronounChoiceCorrect,
  isQuizChoiceCorrect,
  isVerbChoiceCorrect,
  isVocativeOnly,
  isVoiceChoiceCorrect,
  matchesMode,
  pronounGridKind,
  pronounMaxCorrect,
  verbKind,
} from "./gradeAnswers";
import { glossesFromWordList } from "./useWordListGlosses";
import { randomChoicesSelection } from "../quizChoices";
import { scoreDirectory, scoreVerse } from "../utils";

const MODES = [
  "definite article",
  "Conjunction",
  "Preposition",
  "Noun and Adjective",
  "Pronoun",
  "Verb",
  "Particle",
  "Adverb",
];

const word = (body, position) =>
  toLegacyWord(body.verse.words.find((w) => w.position === position));

const correctModes = (w) => MODES.filter((mode) => matchesMode(w.parse, mode));
const correctCells = (w, cells) =>
  cells.filter((cell) => isCaseGridChoiceCorrect(w.parse, cell));
const ARTICLE_GRID = ["vocative", ...CASES, ...NUMBERS, ...GENDERS];

describe("mode choice (Word.jsx)", () => {
  it.each([
    [matt11, 1, "noun Βίβλος", ["Noun and Adjective"]],
    [john15, 2, "article τὸ", ["definite article"]],
    [john15, 4, "preposition ἐν", ["Preposition"]],
    [john15, 1, "conjunction Καὶ", ["Conjunction"]],
    [john15, 11, "pronoun αὐτὸ", ["Pronoun"]],
    [john15, 13, "verb κατέλαβεν", ["Verb"]],
    [matt82, 4, "participle προσελθὼν", ["Verb"]],
    [matt82, 13, "infinitive καθαρίσαι", ["Verb"]],
    [matt82, 3, "adjective λεπρὸς", ["Noun and Adjective"]],
    [matt82, 9, "particle ἐὰν", ["Particle"]],
    [matt1126, 5, "adverb οὕτως", ["Adverb"]],
    [matt1126, 3, "vocative noun Πατήρ", ["Noun and Adjective"]],
  ])("%#: %s accepts exactly %j", (body, position, _label, modes) => {
    expect(correctModes(word(body, position))).toEqual(modes);
  });

  it("marks interjections correct whatever the mode", () => {
    const idou = word(matt82, 2);
    expect(isAutoCorrectWord(idou.parse)).toBe(true);
    expect(isAutoCorrectWord(word(matt11, 1).parse)).toBe(false);
  });
});

describe("article, noun and adjective grid (ArticleGrid.jsx)", () => {
  it("accepts one case, number and gender for a noun in context", () => {
    const noun = word(matt11, 3); // Ἰησοῦ
    expect(correctCells(noun, ARTICLE_GRID)).toEqual(["genitive", "singular", "masculine"]);
    expect(isVocativeOnly(noun.parse)).toBe(false);
    expect(hasPersonAttribute(noun.parse)).toBe(false);
  });

  it("stays lenient for an article with two accepted cases", () => {
    const article = word(john15, 2); // τὸ, nominative in context
    expect(article.acceptedParsing.cases).toEqual(["nominative", "accusative"]);
    expect(correctCells(article, ARTICLE_GRID)).toEqual([
      "nominative",
      "accusative",
      "singular",
      "neuter",
    ]);
  });

  it("accepts every gender the article form can have", () => {
    const ton = word(rom154, 17); // τῶν
    expect(correctCells(ton, ARTICLE_GRID)).toEqual([
      "genitive",
      "plural",
      "masculine",
      "feminine",
      "neuter",
    ]);
  });

  it("makes vocative the only right case of a vocative noun", () => {
    const kyrie = word(matt82, 8); // Κύριε
    expect(isVocativeOnly(kyrie.parse)).toBe(true);
    expect(correctCells(kyrie, ARTICLE_GRID)).toEqual(["vocative", "singular", "masculine"]);
    expect(isCaseGridChoiceCorrect(kyrie.parse, "nominative")).toBe(false);
  });

  it("keeps a vocative-in-context article nominative, as its list item says", () => {
    const ho = word(matt1126, 2); // ὁ before Πατήρ
    expect(isVocativeOnly(ho.parse)).toBe(false);
    expect(correctCells(ho, ARTICLE_GRID)).toEqual(["nominative", "singular", "masculine"]);
  });

  it("keeps accepting nominative, and not vocative, for 'Vocative or nominative'", () => {
    // No word of the SR text has this parsing (C3.2 notes); it comes from the
    // lexicon's V case letter, as Verb Practice still shows it.
    const parse = "A-VSM｜Adjective, Vocative or nominative, singular, masculine";
    expect(isVocativeOnly(parse)).toBe(false);
    expect(isCaseGridChoiceCorrect(parse, "nominative")).toBe(true);
    expect(isCaseGridChoiceCorrect(parse, "vocative")).toBe(false);
  });
});

describe("pronoun grid (PronounGrid.jsx)", () => {
  it("grades a personal pronoun without person on case, number and gender", () => {
    const auto = word(john15, 11); // αὐτὸ
    expect(pronounGridKind(auto.parse)).toBe("normal");
    expect(pronounMaxCorrect(auto.parse)).toBe(3);
    const cells = [...CASES, ...NUMBERS, ...GENDERS, ...PERSONS];
    expect(cells.filter((c) => isPronounChoiceCorrect(auto.parse, c))).toEqual([
      "accusative",
      "singular",
      "neuter",
    ]);
  });

  it("shows persons for a first or second person pronoun", () => {
    const sou = word(matt1126, 9); // σου
    expect(pronounGridKind(sou.parse)).toBe("personal-with-person");
    expect(
      [...PERSONS, ...CASES, ...NUMBERS].filter((c) => isPronounChoiceCorrect(sou.parse, c)),
    ).toEqual(["second", "genitive", "singular"]);
  });

  it("grades a possessive on four cells, number being the possessed word's", () => {
    const hemeteran = word(rom154, 6); // ἡμετέραν
    expect(pronounGridKind(hemeteran.parse)).toBe("possessive");
    expect(pronounMaxCorrect(hemeteran.parse)).toBe(4);
    const cells = [...PERSONS, ...CASES, ...NUMBERS, ...GENDERS];
    expect(cells.filter((c) => isPronounChoiceCorrect(hemeteran.parse, c))).toEqual([
      "first",
      "accusative",
      "singular",
      "feminine",
    ]);
  });

  it("is not shown for other words", () => {
    expect(pronounGridKind(word(matt11, 1).parse)).toBeNull();
    expect(pronounGridKind(word(rom154, 1).parse)).toBe("normal"); // Ὅσα, correlative
  });
});

describe("preposition and conjunction quiz", () => {
  const prepositionGlosses = glossesFromWordList(prepositions);
  const conjunctionGlosses = glossesFromWordList(conjunctions);

  it("compares with quizGloss and finds it among four distinct choices", () => {
    const en = word(john15, 4);
    expect(isPrepositionWord(en.parse)).toBe(true);
    for (let i = 0; i < 20; i++) {
      const choices = randomChoicesSelection(prepositionGlosses, en.quizGloss);
      expect(choices).toHaveLength(4);
      expect(new Set(choices).size).toBe(4);
      expect(choices.filter((c) => isQuizChoiceCorrect(c, en.quizGloss))).toEqual([
        en.quizGloss,
      ]);
    }
  });

  it("works for conjunctions too", () => {
    const kai = word(john15, 1);
    expect(isConjunctionWord(kai.parse)).toBe(true);
    const choices = randomChoicesSelection(conjunctionGlosses, kai.quizGloss);
    expect(choices.filter((c) => isQuizChoiceCorrect(c, kai.quizGloss))).toEqual(["and"]);
  });

  it("has a quiz gloss for every preposition and conjunction in the fixtures", () => {
    for (const body of [john15, matt82, matt1126, rom154]) {
      for (const apiWord of body.verse.words) {
        const w = toLegacyWord(apiWord);
        if (isPrepositionWord(w.parse) || isConjunctionWord(w.parse)) {
          expect(w.quizGloss, w.word).toBeTruthy();
        } else {
          expect(w.quizGloss, w.word).toBeNull();
        }
      }
    }
  });

  it("never accepts an empty answer", () => {
    expect(isQuizChoiceCorrect("", "")).toBe(false);
    expect(isQuizChoiceCorrect("and", null)).toBe(false);
  });
});

describe("adverb and particle grids", () => {
  it("recognise their words", () => {
    expect(isAdverbWord(word(matt1126, 5).parse)).toBe(true);
    expect(isParticleWord(word(matt82, 9).parse)).toBe(true);
    expect(isParticleWord(word(john15, 12).parse)).toBe(true); // οὐ
    expect(isAdverbWord(word(matt82, 9).parse)).toBe(false);
  });
});

describe("verb grid (VerbGrid.jsx)", () => {
  const TENSES = ["present", "imperfect", "future", "aorist", "perfect", "pluperfect"];
  const MOODS = ["indicative", "subjunctive", "imperative"];

  it("grades a 2nd aorist finite verb", () => {
    const v = word(john15, 13); // κατέλαβεν, V-2AAI-3S
    expect(verbKind(v.parse)).toBe("finite");
    expect(TENSES.filter((t) => isVerbChoiceCorrect(v.parse, t))).toEqual(["aorist"]);
    expect(MOODS.filter((m) => isVerbChoiceCorrect(v.parse, m))).toEqual(["indicative"]);
    expect(PERSONS.filter((p) => isVerbChoiceCorrect(v.parse, p))).toEqual(["third"]);
    expect(NUMBERS.filter((n) => isVerbChoiceCorrect(v.parse, n))).toEqual(["singular"]);
    expect(isVoiceChoiceCorrect(v.parse, "active", { parsingMode: true })).toBe(true);
    expect(isVoiceChoiceCorrect(v.parse, "passive", { parsingMode: true })).toBe(false);
    expect(hasSecondaryEnding(v.parse, "2nd aorist")).toBe(false);
  });

  it("knows an imperfect third singular has no shared ending", () => {
    const v = word(matt82, 5); // προσεκύνει, V-IAI-3S
    expect(TENSES.filter((t) => isVerbChoiceCorrect(v.parse, t))).toEqual(["imperfect", "perfect"]);
    expect(hasSecondaryEnding(v.parse, "imperfect")).toBe(false);
  });

  it("grades a deponent by the learner's setting", () => {
    const v = word(matt82, 11); // δύνασαί, Middle or Passive deponent
    expect(isVoiceChoiceCorrect(v.parse, "deponent", { parsingMode: true })).toBe(true);
    expect(isVoiceChoiceCorrect(v.parse, "middle/passive", { parsingMode: true })).toBe(false);
    expect(
      isVoiceChoiceCorrect(v.parse, "middle/passive", {
        parsingMode: true,
        enableDeponentVerbs: false,
      }),
    ).toBe(true);
    expect(isVoiceChoiceCorrect(v.parse, "indicative")).toBeNull();
  });

  it("grades a participle's case, number and gender", () => {
    const p = word(matt82, 4); // προσελθὼν, V-2AAP-NSM
    expect(verbKind(p.parse)).toBe("participle");
    expect(isVocativeOnly(p.parse)).toBe(false);
    expect([...CASES, ...NUMBERS, ...GENDERS].filter((c) => isVerbChoiceCorrect(p.parse, c))).toEqual([
      "nominative",
      "singular",
      "masculine",
    ]);
  });

  it("grades the vocative cell of a vocative participle", () => {
    const parse = "V-PAP-VSM｜Verb, present, active, Participle, Vocative, singular, masculine";
    expect(isVocativeOnly(parse)).toBe(true);
    expect(isVerbChoiceCorrect(parse, "vocative")).toBe(true);
    expect(isVerbChoiceCorrect(parse, "nominative")).toBe(false);
  });

  it("recognises an infinitive", () => {
    expect(verbKind(word(matt82, 13).parse)).toBe("infinitive");
    expect(verbKind(word(matt11, 1).parse)).toBeNull();
  });
});

describe("scoreVerse over verse words", () => {
  it("adds the points of each word's part of speech", () => {
    const words = john15.verse.words.map(toLegacyWord);
    // 2 conjunctions, 3 articles, 3 nouns, 1 preposition, 1 pronoun,
    // 2 finite verbs, 1 particle.
    const expected =
      2 * scoreDirectory.Conjunction +
      3 * scoreDirectory["definite article"] +
      3 * scoreDirectory.Noun +
      scoreDirectory.Preposition +
      scoreDirectory["Personal pronoun"] +
      2 * scoreDirectory.Verb +
      scoreDirectory.Particle;
    expect(scoreVerse(words)).toBe(expected);
  });
});
