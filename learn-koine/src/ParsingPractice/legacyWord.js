// Adapter from a content API verse word (docs/design/content-api.md, 4.3) to
// the word object the Parsing Practice grids were written for (what
// `parseWord` used to return, plus what `wordSlice.setWord` derived).
// Section 5.3 of the design lists the mapping.

const FULL_WIDTH_BAR = "｜";

// "Noun", "Verb", "definite article", "Personal pronoun" ...
export function partOfSpeechFromDescription(description) {
  if (!description) return "";
  return description.split(", ")[0];
}

// Same, from a legacy parse string `CODE｜description`. Article strings
// (`{...} definite article`) have no bar and give "definite article".
export function partOfSpeechFromParse(parse) {
  if (typeof parse !== "string" || parse === "") return "";
  const barIndex = parse.indexOf(FULL_WIDTH_BAR);
  if (barIndex === -1) {
    return parse.endsWith("definite article") ? "definite article" : "";
  }
  return partOfSpeechFromDescription(parse.slice(barIndex + 1));
}

export function toLegacyWord(apiWord) {
  const text = apiWord?.text ?? "";
  const parse = apiWord?.legacyParse ?? "";
  return {
    word: text,
    parse,
    gNum: apiWord?.lemma?.strong ?? "",
    gloss: apiWord?.gloss ?? "",
    partOfSpeech:
      partOfSpeechFromDescription(apiWord?.parsing?.description) ||
      partOfSpeechFromParse(parse),
    quizGloss: apiWord?.quizGloss ?? null,
    acceptedParsing: apiWord?.acceptedParsing ?? null,
    // What the verse shows: punctuation and the ˚ marker around the word.
    display: `${apiWord?.prefix ?? ""}${text}${apiWord?.suffix ?? ""}`,
    position: apiWord?.position ?? null,
  };
}
