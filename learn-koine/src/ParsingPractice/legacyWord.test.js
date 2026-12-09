import john15 from "../test/fixtures/content-api/verse-John.1.5.json";
import matt11 from "../test/fixtures/content-api/verse-Matt.1.1.json";
import {
  partOfSpeechFromDescription,
  partOfSpeechFromParse,
  toLegacyWord,
} from "./legacyWord";

const wordAt = (body, position) =>
  body.verse.words.find((w) => w.position === position);

describe("toLegacyWord", () => {
  it("maps a noun as parseWord did, with the display text", () => {
    const word = toLegacyWord(wordAt(matt11, 4)); // ˚Χριστοῦ,
    expect(word).toEqual({
      word: "Χριστοῦ",
      parse: "N-GSM-T｜Noun, genitive, singular, masculine, Title",
      gNum: "G5547",
      gloss: "Christ",
      partOfSpeech: "Noun",
      quizGloss: null,
      acceptedParsing: null,
      display: "˚Χριστοῦ,",
      position: 4,
    });
  });

  it("keeps an article's lenient legacyParse and acceptedParsing", () => {
    const word = toLegacyWord(wordAt(john15, 2)); // τὸ
    expect(word.partOfSpeech).toBe("definite article");
    expect(word.parse).toBe(
      '{"case":["nominative","accusative"],"number":"singular","gender":["neuter"]} definite article',
    );
    expect(word.acceptedParsing).toEqual({
      cases: ["nominative", "accusative"],
      numbers: ["singular"],
      genders: ["neuter"],
    });
  });

  it("carries the quiz gloss of prepositions and conjunctions", () => {
    expect(toLegacyWord(wordAt(john15, 4)).quizGloss).toBe("in/on/among");
    expect(toLegacyWord(wordAt(john15, 1)).quizGloss).toBe("and");
    expect(toLegacyWord(wordAt(john15, 4)).partOfSpeech).toBe("Preposition");
  });

  it("takes the part of speech from the first description segment", () => {
    expect(toLegacyWord(wordAt(john15, 11)).partOfSpeech).toBe("Personal pronoun");
    expect(toLegacyWord(wordAt(john15, 13)).partOfSpeech).toBe("Verb");
  });

  it("copes with missing fields", () => {
    expect(toLegacyWord({ text: "λόγος" })).toMatchObject({
      word: "λόγος",
      parse: "",
      gNum: "",
      partOfSpeech: "",
      quizGloss: null,
      acceptedParsing: null,
      display: "λόγος",
    });
  });
});

describe("part of speech helpers", () => {
  it("reads descriptions and legacy parse strings", () => {
    expect(partOfSpeechFromDescription("Noun, genitive, singular, masculine")).toBe("Noun");
    expect(partOfSpeechFromDescription(null)).toBe("");
    expect(partOfSpeechFromParse("V-PAI-3S｜Verb, present, active, indicative, third, singular")).toBe("Verb");
    expect(partOfSpeechFromParse('{"case":["dative"]} definite article')).toBe("definite article");
    expect(partOfSpeechFromParse("")).toBe("");
    expect(partOfSpeechFromParse(undefined)).toBe("");
  });
});
