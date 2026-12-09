import { parseWord, removePunctuation } from "./parseLexicon";

describe("removePunctuation", () => {
  it("strips Greek and English punctuation", () => {
    expect(removePunctuation("“Αἶρε αὐτόν.”")).toBe("Αἶρε αὐτόν");
    expect(removePunctuation("λόγος,")).toBe("λόγος");
    expect(removePunctuation("θεός·")).toBe("θεός");
  });
});

describe("parseWord", () => {
  it("parses a noun found in the lexicon", () => {
    const result = parseWord("λόγος");
    expect(result.word).toBe("λόγος");
    expect(result.parse).toContain("Noun");
    expect(result.gNum).toBeTruthy();
    expect(result.gloss).toBeTruthy();
  });

  it("ignores trailing punctuation", () => {
    expect(parseWord("λόγος,")).toEqual(parseWord("λόγος"));
  });

  it("falls back to the lowercase form for capitalised words", () => {
    const result = parseWord("Ἄβυσσον");
    expect(result.word).toBe("ἄβυσσον");
  });

  it("marks definite articles", () => {
    expect(parseWord("τοῦ").parse).toContain("definite article");
  });

  it("reports words missing from the lexicon", () => {
    expect(parseWord("notgreek")).toEqual({
      word: "Word not in Lexicon",
      parse: "",
      gNum: "",
    });
  });
});
