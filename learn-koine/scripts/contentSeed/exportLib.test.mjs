import { describe, expect, it } from "vitest";
import {
  duplicatesIn,
  extractParadigmObjects,
  extractVocabularyRaw,
  jsxText,
  paradigmAttributes,
  paradigmCellSegments,
  paradigmRenderOrder,
  parseVocabularyLine,
  readUsfmBook,
  slugFromName,
  sourceObjectKeys,
  splitParse,
  toJsonText,
  toNfcDeep,
  vocabularyRecords,
  wordUsageRecord,
} from "./exportLib.mjs";

const styles = { augmentStyle: "augment", reduplicationStyle: "reduplication", endingStyle: "ending" };

describe("toNfcDeep", () => {
  it("normalises strings and keys and counts the changes", () => {
    const counter = { changed: 0 };
    const decomposed = String.fromCodePoint(0x3b1, 0x301); // alpha + combining acute
    const oxiaAlpha = String.fromCodePoint(0x1f71); // alpha with oxia; NFC maps it to U+03AC
    const tonosAlpha = String.fromCodePoint(0x3ac);
    const result = toNfcDeep({ [oxiaAlpha]: [decomposed, "λόγος", 3, null] }, counter);
    expect(result).toEqual({ [tonosAlpha]: [tonosAlpha, "λόγος", 3, null] });
    expect(counter.changed).toBe(2);
  });
});

describe("toJsonText", () => {
  it("uses two-space indentation and ends with a newline", () => {
    expect(toJsonText({ a: [1] })).toBe('{\n  "a": [\n    1\n  ]\n}\n');
  });
});

describe("splitParse", () => {
  it("splits on the full-width bar without trimming", () => {
    expect(splitParse("V-2AAN｜Verb, 2nd aorist, active, Infinitive")).toEqual({
      ok: true,
      code: "V-2AAN",
      description: "Verb, 2nd aorist, active, Infinitive",
      reason: null,
    });
    expect(splitParse("N-ASF｜Noun, accusative, singular, feminine ").description).toBe("Noun, accusative, singular, feminine ");
  });

  it("rejects strings without exactly one separator", () => {
    expect(splitParse("N-ASF|Noun").ok).toBe(false);
    expect(splitParse("A｜B｜C").reason).toContain("found 2");
    expect(splitParse(undefined).ok).toBe(false);
    expect(splitParse("｜Noun").ok).toBe(false);
  });
});

describe("wordUsageRecord", () => {
  it("keeps the source values and flags problems", () => {
    expect(wordUsageRecord("Ἀαρών", { parse: "N-NSM-P｜Noun, Person", GN: "G2", gloss: "Aaron" })).toEqual({
      form: "Ἀαρών",
      code: "N-NSM-P",
      description: "Noun, Person",
      gn: "G2",
      gloss: "Aaron",
    });
    const missing = wordUsageRecord("ὕστερον", { parse: "A-ASN-C｜Adjective", GN: "G5306" });
    expect(missing.gloss).toBeNull();
    expect(missing.issues.map((issue) => issue.code)).toEqual(["missing-gloss"]);
    const broken = wordUsageRecord("x", { parse: "no separator", GN: "G1", gloss: " y" });
    expect(broken.parse).toBe("no separator");
    expect(broken.issues.map((issue) => issue.code)).toEqual(["parse-split", "gloss-whitespace"]);
  });
});

describe("parseVocabularyLine", () => {
  it("reads headword, gloss and frequency", () => {
    expect(parseVocabularyLine("ὁ, ἡ, τό\tthe \t19889")).toEqual({
      headword: "ὁ, ἡ, τό",
      gloss: "the ",
      frequency: 19889,
      rawFrequency: "19889",
      fieldCount: 3,
      issues: [],
    });
  });

  it("flags a line with a missing tab instead of repairing it", () => {
    const parsed = parseVocabularyLine("ἔχουσιν\tthey have, hold 708");
    expect(parsed.gloss).toBe("they have, hold 708");
    expect(parsed.frequency).toBeNull();
    expect(parsed.issues.map((issue) => issue.code)).toEqual(["malformed-line"]);
  });

  it("flags a frequency that is not a whole number", () => {
    expect(parseVocabularyLine("λόγος\tword\t12a").issues.map((issue) => issue.code)).toEqual(["bad-frequency"]);
  });
});

describe("vocabulary extraction", () => {
  const source = "// header\n\nlet vocabListRaw = `ἐσθίω\tto eat\t157\nκαί\tand\t9158\nἐσθίω\tI eat\t1`;\n";

  it("finds the raw list and its first file line", () => {
    expect(extractVocabularyRaw(source)).toEqual({ raw: "ἐσθίω\tto eat\t157\nκαί\tand\t9158\nἐσθίω\tI eat\t1", firstLine: 3 });
  });

  it("keeps every line and marks duplicates with the line the app uses", () => {
    const { raw, firstLine } = extractVocabularyRaw(source);
    const records = vocabularyRecords(raw, firstLine);
    expect(records).toHaveLength(3);
    expect(records[0]).toMatchObject({ sortOrder: 1, line: 3, frequency: 157, duplicateLines: [3, 5] });
    expect(records[0].issues[0].detail).toContain("the app uses line 5");
    expect(records[1].issues).toBeUndefined();
  });

  it("refuses a template string with escapes", () => {
    expect(() => extractVocabularyRaw("let vocabListRaw = `a\\tb`;")).toThrow(/escapes/);
  });
});

describe("paradigm cells", () => {
  it("applies JSX whitespace rules", () => {
    expect(jsxText("\n      ")).toBe("");
    expect(jsxText("λυ")).toBe("λυ");
    expect(jsxText("a\n   b\n")).toBe("a b");
  });

  it("extracts augment, stem and ending segments", () => {
    const inner = "\n      <i style={augmentStyle}>ἔ</i>λυ<b style={endingStyle}>σα</b>\n    ";
    expect(paradigmCellSegments(inner, styles)).toEqual([
      { type: "augment", text: "ἔ" },
      { type: "stem", text: "λυ" },
      { type: "ending", text: "σα" },
    ]);
  });

  it("drops the line break between two styled elements", () => {
    const inner = "\n      <i style={augmentStyle}>ἐ</i>\n      <i style={reduplicationStyle}>λέ</i>λυ<b style={endingStyle}>κειν</b>\n    ";
    expect(paradigmCellSegments(inner, styles).map((segment) => segment.type)).toEqual(["augment", "reduplication", "stem", "ending"]);
  });

  it("throws on markup it does not know", () => {
    expect(() => paradigmCellSegments("<u>λυ</u>", styles)).toThrow(/Unrecognised/);
    expect(() => paradigmCellSegments("<i style={otherStyle}>λυ</i>", styles)).toThrow(/Unknown style/);
    expect(() => paradigmCellSegments("λυ{x}", styles)).toThrow(/Expression/);
  });

  it("reads tense, voice and mood from the name", () => {
    expect(paradigmAttributes("Second Aorist Middle Indicative")).toEqual({ tense: "aorist", isSecondForm: true, voice: "middle", mood: "indicative" });
    expect(paradigmAttributes("Present Middle/Passive Imperative")).toEqual({ tense: "present", isSecondForm: false, voice: "middle-passive", mood: "imperative" });
    expect(paradigmAttributes("Noun Second Declension")).toBeNull();
    expect(slugFromName("Present Middle/Passive Imperative")).toBe("present-middle-passive-imperative");
  });

  it("extracts whole paradigm objects, blank cells included", () => {
    const source = [
      "const augmentStyle = {",
      '  color: "#1769d2",',
      "};",
      "const endingStyle = {",
      '  color: "red",',
      "};",
      "const presentActiveImperative = {",
      '  name: "Present Active Imperative",',
      "  firstSingular: <p>—</p>,",
      "  secondSingular: (",
      "    <p>",
      "      λῦ<b style={endingStyle}>ε</b>",
      "    </p>",
      "  ),",
      "};",
      "const X = () => <Paradigms tense={presentActiveImperative} />;",
    ].join("\n");
    const { styles: found, paradigms } = extractParadigmObjects(source);
    expect(found).toEqual({ augmentStyle: "augment", endingStyle: "ending" });
    expect(paradigms).toEqual([
      {
        identifier: "presentActiveImperative",
        name: "Present Active Imperative",
        cells: [
          { rowKey: "first", columnKey: "singular", sourceKey: "firstSingular", form: "—", isBlank: true, segments: [] },
          {
            rowKey: "second",
            columnKey: "singular",
            sourceKey: "secondSingular",
            form: "λῦε",
            isBlank: false,
            segments: [{ type: "stem", text: "λῦ" }, { type: "ending", text: "ε" }],
          },
        ],
      },
    ]);
    expect(paradigmRenderOrder(source)).toEqual(["presentActiveImperative"]);
  });
});

describe("source checks", () => {
  it("lists object keys as written, ignoring comments, and finds duplicates", () => {
    const source = 'export const list = {\n  διά: "through",\n  // κατά: "down",\n  "Διά": "through",\n  διά: "again",\n  /*\n  ἐν: "in",\n  */\n};\n';
    const keys = sourceObjectKeys(source, "list");
    expect(keys).toEqual(["διά", "Διά", "διά"]);
    expect(duplicatesIn(keys)).toEqual(["διά"]);
  });

  it("reads the USFM id and verse numbers per chapter", () => {
    const usfm = "\\id 2JN Statistical Restoration\n\\h Ἰωάννου Β\n\\c 1\n\\p\n\\v 1\n\\w a\\w*\n\\v 2\n\\c 2\n\\v 1 \\v 3\n";
    expect(readUsfmBook(usfm)).toEqual({ id: "2JN", chapterVerseCounts: [2, 3], verseCount: 4 });
  });
});
