// The answer checks the Parsing Practice grids make, as pure functions of a
// word's legacy parse string (`legacyParse` from the content API). The grids
// call these, and the mirror test (gradeAnswers.mirror.test.js) runs them
// over recorded API responses (docs/design/content-api.md, 5.4 and 11.3).

export const CASES = ["nominative", "genitive", "dative", "accusative"];
export const NUMBERS = ["singular", "plural"];
export const GENDERS = ["masculine", "feminine", "neuter"];
export const PERSONS = ["first", "second", "third"];

// W1, W2: words marked correct whatever mode is picked.
export const isAutoCorrectWord = (parse) =>
  parse.includes("Interjection") ||
  parse.includes("Hebrew transliterated word (indeclinable)");

// W3 to W5: is `mode` (a choice in the word popup) right for this word?
export function matchesMode(parse, mode) {
  if (!parse) return false;
  if (mode === "Noun and Adjective") {
    return parse.includes("Noun") || parse.includes("Adjective");
  }
  if (mode === "Pronoun") return parse.includes("pronoun");
  return parse.includes(mode);
}

// A1: the vocative-only marker. "Vocative or nominative" words do not get it
// and accept nominative instead.
export const isVocativeOnly = (parse) =>
  parse.includes("Vocative") && !parse.includes("nominative");

// A2: the gender row is labelled with persons instead.
export const hasPersonAttribute = (parse) =>
  PERSONS.some((person) => parse.includes(person));

// A3 to A5 (and the participle cells of the verb grid): is a case, number,
// gender or person cell right? "vocative" is right exactly when the marker is
// shown, so a word that is vocative in context can be scored.
export function isCaseGridChoiceCorrect(parse, choice) {
  if (choice === "vocative") return isVocativeOnly(parse);
  return parse.includes(choice);
}

// P1, P2: which pronoun grid to show; null when the word is not a pronoun.
export function pronounGridKind(parse) {
  if (!parse.includes("pronoun")) return null;
  if (parse.includes("Reflexive")) return "reflexive";
  if (parse.includes("Possessive")) return "possessive";
  if (parse.includes("Personal") && hasPersonAttribute(parse)) {
    return "personal-with-person";
  }
  return "normal";
}

// How many right cells end a pronoun.
export const pronounMaxCorrect = (parse) =>
  parse.includes("Reflexive") || parse.includes("Possessive") ? 4 : 3;

// P3.
export const isPronounChoiceCorrect = (parse, choice) => parse.includes(choice);

// G1, G2: the preposition and conjunction quiz.
export const isPrepositionWord = (parse) => parse.includes("Preposition");
export const isConjunctionWord = (parse) => parse.includes("Conjunction");
export const isQuizChoiceCorrect = (choice, quizGloss) =>
  quizGloss != null && quizGloss !== "" && choice === quizGloss;

// G3, G4.
export const isAdverbWord = (parse) => parse.includes("Adverb");
export const isParticleWord = (parse) => parse.includes("Particle");

// V1: finite verb, participle or infinitive; null when not a verb.
export function verbKind(parse) {
  if (parse.includes("Participle")) return "participle";
  if (parse.includes("Infinitive")) return "infinitive";
  if (parse.includes("Verb")) return "finite";
  return null;
}

// V4: the imperfect and 2nd aorist cells that also count as right when the
// ending is shared (first singular and third plural active indicative).
export const hasSecondaryEnding = (parse, tense) =>
  parse.includes(`${tense}, active, indicative, first, singular`) ||
  parse.includes(`${tense}, active, indicative, third, plural`);

// V5: the voice cells. Returns null when `choice` is not a voice cell.
export function isVoiceChoiceCorrect(
  parse,
  choice,
  { parsingMode = false, enableDeponentVerbs = true } = {},
) {
  const normalizedChoice = choice.toLowerCase();
  const normalizedParse = parse.toLowerCase();
  const isVoiceChoice = [
    "active",
    "middle",
    "passive",
    "deponent",
    "middle/passive",
  ].includes(normalizedChoice);
  if (!isVoiceChoice) return null;

  if (parsingMode && normalizedParse.includes("deponent")) {
    return enableDeponentVerbs
      ? normalizedChoice === "deponent"
      : ["middle", "passive", "middle/passive"].includes(normalizedChoice);
  }

  if (normalizedChoice === "deponent") {
    return normalizedParse.includes("deponent");
  }
  if (normalizedChoice === "middle/passive") {
    return (
      normalizedParse.includes("middle") || normalizedParse.includes("passive")
    );
  }
  return normalizedParse.includes(normalizedChoice);
}

// V2, V6, V7 and the vocative cell: any other verb grid cell (voice cells go
// through isVoiceChoiceCorrect first).
export const isVerbChoiceCorrect = (parse, choice) =>
  isCaseGridChoiceCorrect(parse, choice);
