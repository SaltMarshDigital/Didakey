// Pure helpers for scripts/exportContentSeed.mjs (plan item C2).
// Nothing here touches the file system, so every function can be unit tested.

export const PARSE_SEPARATOR = "｜"; // U+FF5C FULLWIDTH VERTICAL LINE

// ---------------------------------------------------------------------------
// Unicode normalisation
// ---------------------------------------------------------------------------

/**
 * Returns a deep copy of `value` with every string (object keys included) in
 * Unicode NFC. `counter.changed` is increased once per string that changed.
 */
export const toNfcDeep = (value, counter = { changed: 0 }) => {
  if (typeof value === "string") {
    const normalized = value.normalize("NFC");
    if (normalized !== value) counter.changed += 1;
    return normalized;
  }
  if (Array.isArray(value)) return value.map((item) => toNfcDeep(item, counter));
  if (value && typeof value === "object") {
    return Object.fromEntries(
      Object.entries(value).map(([key, item]) => [toNfcDeep(key, counter), toNfcDeep(item, counter)]),
    );
  }
  return value;
};

export const isNfc = (value) => value === value.normalize("NFC");

/** JSON with 2-space indentation and a trailing newline. */
export const toJsonText = (value) => `${JSON.stringify(value, null, 2)}\n`;

const hasOuterWhitespace = (value) => typeof value === "string" && value !== value.trim();

// ---------------------------------------------------------------------------
// wordUsages
// ---------------------------------------------------------------------------

/**
 * Splits a `parse` string such as "V-2AAN｜Verb, 2nd aorist, active, Infinitive"
 * into its code and description. Neither part is trimmed, so
 * `code + "｜" + description === parse` whenever `ok` is true.
 */
export const splitParse = (parse) => {
  if (typeof parse !== "string") {
    return { ok: false, code: null, description: null, reason: `parse is ${typeof parse}, not a string` };
  }
  const parts = parse.split(PARSE_SEPARATOR);
  if (parts.length !== 2) {
    return {
      ok: false,
      code: null,
      description: null,
      reason: `expected exactly one "${PARSE_SEPARATOR}", found ${parts.length - 1}`,
    };
  }
  const [code, description] = parts;
  if (code === "" || description === "") {
    return { ok: false, code, description, reason: "empty code or description" };
  }
  return { ok: true, code, description, reason: null };
};

/**
 * Converts one `wordUsages` entry to a seed record. Strings are not yet NFC;
 * the caller normalises the whole document at the end.
 */
export const wordUsageRecord = (form, entry) => {
  const issues = [];
  const split = splitParse(entry.parse);
  const record = {
    form,
    code: split.code,
    description: split.description,
    gn: entry.GN === undefined ? null : entry.GN,
    gloss: entry.gloss === undefined ? null : entry.gloss,
  };
  if (!split.ok) {
    record.parse = entry.parse === undefined ? null : entry.parse;
    issues.push({ code: "parse-split", detail: split.reason });
  } else if (hasOuterWhitespace(split.code) || hasOuterWhitespace(split.description)) {
    issues.push({ code: "parse-whitespace", detail: "code or description has leading or trailing whitespace" });
  }
  if (entry.GN === undefined) issues.push({ code: "missing-gn", detail: "entry has no GN field" });
  if (entry.gloss === undefined) issues.push({ code: "missing-gloss", detail: "entry has no gloss field" });
  else if (hasOuterWhitespace(entry.gloss)) {
    issues.push({ code: "gloss-whitespace", detail: "gloss has leading or trailing whitespace" });
  }
  const extraFields = Object.keys(entry).filter((key) => !["parse", "GN", "gloss"].includes(key)).sort();
  if (extraFields.length > 0) {
    record.extra = Object.fromEntries(extraFields.map((key) => [key, entry[key]]));
    issues.push({ code: "extra-fields", detail: `unexpected fields: ${extraFields.join(", ")}` });
  }
  if (issues.length > 0) record.issues = issues;
  return record;
};

// ---------------------------------------------------------------------------
// Vocabulary
// ---------------------------------------------------------------------------

/**
 * Parses one line of the tab-separated vocabulary list exactly as the app
 * does (`line.split("\t")`, first three fields), and also reports problems.
 */
export const parseVocabularyLine = (line) => {
  const fields = line.split("\t");
  const [headword, gloss, rawFrequency] = fields;
  const issues = [];
  if (fields.length !== 3) {
    issues.push({
      code: "malformed-line",
      detail: `expected 3 tab-separated fields, found ${fields.length}`,
    });
  }
  let frequency = null;
  if (rawFrequency === undefined) {
    // Reported by malformed-line above.
  } else if (/^\d+$/.test(rawFrequency)) {
    frequency = Number(rawFrequency);
  } else {
    issues.push({ code: "bad-frequency", detail: `frequency ${JSON.stringify(rawFrequency)} is not a whole number` });
  }
  if (line.includes("\r")) issues.push({ code: "carriage-return", detail: "line contains a carriage return" });
  return {
    headword,
    gloss: gloss === undefined ? null : gloss,
    frequency,
    rawFrequency: rawFrequency === undefined ? null : rawFrequency,
    fieldCount: fields.length,
    issues,
  };
};

/**
 * Finds the vocabulary template string in the source of vocabularyWords.js.
 * Returns the text between the backticks and the 1-based file line of the
 * first list line.
 */
export const extractVocabularyRaw = (source) => {
  const marker = "let vocabListRaw = `";
  const start = source.indexOf(marker);
  if (start < 0) throw new Error("Could not find `let vocabListRaw = `` in vocabularyWords.js.");
  const textStart = start + marker.length;
  const end = source.indexOf("`;", textStart);
  if (end < 0) throw new Error("Could not find the end of the vocabulary template string.");
  const raw = source.slice(textStart, end);
  if (raw.includes("\\") || raw.includes("${")) {
    throw new Error("The vocabulary template string contains escapes or substitutions; reading it as text would be wrong.");
  }
  const firstLine = source.slice(0, textStart).split("\n").length;
  return { raw, firstLine };
};

/**
 * Builds vocabulary records from the raw list. Every line is kept; duplicate
 * headwords are marked, and so is which occurrence the app uses today (the
 * last one, because `vocabListObj[headword] = …` overwrites).
 */
export const vocabularyRecords = (raw, firstLine) => {
  const lines = raw.split("\n");
  const records = lines.map((line, index) => {
    const parsed = parseVocabularyLine(line);
    const record = {
      sortOrder: index + 1,
      line: firstLine + index,
      headword: parsed.headword,
      gloss: parsed.gloss,
      frequency: parsed.frequency,
    };
    if (parsed.issues.length > 0) {
      record.raw = line;
      record.issues = parsed.issues;
    }
    return record;
  });
  markDuplicateHeadwords(records, (record) => record.headword, "duplicate-headword");
  return records;
};

/**
 * Marks records whose key (as returned by keyOf) occurs more than once.
 * Adds `duplicateLines` (all lines with that key, ascending) and an issue.
 * Returns the number of keys that are duplicated.
 */
export const markDuplicateHeadwords = (records, keyOf, issueCode) => {
  const byKey = new Map();
  records.forEach((record) => {
    const key = keyOf(record);
    if (!byKey.has(key)) byKey.set(key, []);
    byKey.get(key).push(record);
  });
  let duplicatedKeys = 0;
  byKey.forEach((group) => {
    if (group.length < 2) return;
    duplicatedKeys += 1;
    const lines = group.map((record) => record.line);
    const used = lines[lines.length - 1];
    group.forEach((record) => {
      record.duplicateLines = lines;
      record.issues = record.issues || [];
      record.issues.push({
        code: issueCode,
        detail: `headword occurs on lines ${lines.join(", ")}; the app uses line ${used}`,
      });
    });
  });
  return duplicatedKeys;
};

// ---------------------------------------------------------------------------
// Paradigms (HelpTool.jsx)
// ---------------------------------------------------------------------------

export const PARADIGM_CELL_KEYS = [
  ["firstSingular", "first", "singular"],
  ["secondSingular", "second", "singular"],
  ["thirdSingular", "third", "singular"],
  ["firstPlural", "first", "plural"],
  ["secondPlural", "second", "plural"],
  ["thirdPlural", "third", "plural"],
];

/**
 * Finds `const <name>Style = { … }` objects. Returns a map from the style
 * constant name to its segment type when the name is <type>Style for one of
 * the known segment types (augment, reduplication, ending).
 */
export const findSegmentStyles = (source) => {
  const styles = {};
  const pattern = /^const (augment|reduplication|ending)Style = \{/gm;
  let match;
  while ((match = pattern.exec(source)) !== null) styles[`${match[1]}Style`] = match[1];
  return styles;
};

/**
 * Applies JSX's whitespace rule to a text child: lines are trimmed (except
 * the outer edges of the first and last line), blank lines are dropped, and
 * the remaining lines are joined with one space.
 */
export const jsxText = (text) => {
  if (!text.includes("\n")) return text;
  const lines = text.split("\n");
  const kept = [];
  lines.forEach((line, index) => {
    let value = line;
    if (index > 0) value = value.replace(/^[ \t]+/, "");
    if (index < lines.length - 1) value = value.replace(/[ \t]+$/, "");
    if (value !== "") kept.push(value);
  });
  return kept.join(" ");
};

/**
 * Turns the inner JSX of one paradigm cell (`<p>…</p>` content) into ordered
 * segments. Styled elements become their style's type; plain text is `stem`.
 * Throws on anything it does not recognise, so the export never guesses.
 */
export const paradigmCellSegments = (innerJsx, styles) => {
  const segments = [];
  const element = /<(i|b)\s+style=\{(\w+)\}>([^<]*)<\/\1>/y;
  let position = 0;
  const pushText = (type, text) => {
    if (text === "") return;
    const last = segments[segments.length - 1];
    if (last && last.type === type && type === "stem") last.text += text;
    else segments.push({ type, text });
  };
  while (position < innerJsx.length) {
    if (innerJsx[position] === "<") {
      element.lastIndex = position;
      const match = element.exec(innerJsx);
      if (!match) throw new Error(`Unrecognised JSX in paradigm cell: ${JSON.stringify(innerJsx.slice(position))}`);
      const type = styles[match[2]];
      if (!type) throw new Error(`Unknown style ${match[2]} in paradigm cell ${JSON.stringify(innerJsx)}`);
      if (/[{}]/.test(match[3])) throw new Error(`Expression inside styled element: ${JSON.stringify(match[0])}`);
      pushText(type, jsxText(match[3]));
      position = element.lastIndex;
    } else {
      const next = innerJsx.indexOf("<", position);
      const end = next < 0 ? innerJsx.length : next;
      const text = innerJsx.slice(position, end);
      if (/[{}]/.test(text)) throw new Error(`Expression in paradigm cell text: ${JSON.stringify(text)}`);
      pushText("stem", jsxText(text));
      position = end;
    }
  }
  return segments;
};

/** Reads tense, voice and mood from a paradigm name such as "Present Middle/Passive Indicative". */
export const paradigmAttributes = (name) => {
  const match = /^(Second )?(Present|Imperfect|Future|Aorist|Perfect|Pluperfect) (Active|Middle\/Passive|Middle|Passive) (Indicative|Subjunctive|Optative|Imperative)$/.exec(name);
  if (!match) return null;
  return {
    tense: match[2].toLowerCase(),
    isSecondForm: Boolean(match[1]),
    voice: match[3] === "Middle/Passive" ? "middle-passive" : match[3].toLowerCase(),
    mood: match[4].toLowerCase(),
  };
};

export const slugFromName = (name) => name
  .toLowerCase()
  .replace(/[^a-z0-9]+/g, "-")
  .replace(/^-|-$/g, "");

/**
 * Extracts every `const x = { name: "…", firstSingular: <p>…</p>, … }`
 * paradigm object from the source of HelpTool.jsx, in source order.
 */
export const extractParadigmObjects = (source) => {
  const styles = findSegmentStyles(source);
  const objectPattern = /^const (\w+) = \{\n {2}name: "([^"]*)",\n([\s\S]*?)^\};/gm;
  const paradigms = [];
  let match;
  while ((match = objectPattern.exec(source)) !== null) {
    const [, identifier, name, body] = match;
    const cellPattern = /^ {2}(\w+): (?:\(\s*)?<p>([\s\S]*?)<\/p>(?:\s*\))?,$/gm;
    const cells = [];
    let cellMatch;
    let consumed = "";
    while ((cellMatch = cellPattern.exec(body)) !== null) {
      const [whole, sourceKey, inner] = cellMatch;
      consumed += whole;
      const keys = PARADIGM_CELL_KEYS.find(([key]) => key === sourceKey);
      if (!keys) throw new Error(`Unknown cell key ${sourceKey} in ${identifier}`);
      const innerText = jsxText(inner);
      const isBlank = innerText.trim() === "—";
      const segments = isBlank ? [] : paradigmCellSegments(inner, styles);
      cells.push({
        rowKey: keys[1],
        columnKey: keys[2],
        sourceKey,
        form: isBlank ? innerText.trim() : segments.map((segment) => segment.text).join(""),
        isBlank,
        segments,
      });
    }
    const leftover = body.replace(cellPattern, "").trim();
    if (leftover !== "" || consumed === "") {
      throw new Error(`Paradigm ${identifier} has content the extractor does not understand: ${JSON.stringify(leftover)}`);
    }
    paradigms.push({ identifier, name, cells });
  }
  return { styles, paradigms };
};

/** The order in which HelpTabs renders `<Paradigms tense={x} />`. */
export const paradigmRenderOrder = (source) => [...source.matchAll(/<Paradigms tense=\{(\w+)\} \/>/g)].map((match) => match[1]);

// ---------------------------------------------------------------------------
// Object-literal source checks
// ---------------------------------------------------------------------------

/**
 * Lists the top-level keys of `export const <name> = { … }` as written in the
 * source text (after removing comments). Used to detect duplicate keys, which
 * JavaScript silently collapses when the module is imported.
 */
export const sourceObjectKeys = (source, exportName) => {
  const start = source.indexOf(`export const ${exportName} = {`);
  if (start < 0) throw new Error(`Could not find export const ${exportName}.`);
  const end = source.indexOf("\n};", start);
  if (end < 0) throw new Error(`Could not find the end of ${exportName}.`);
  const body = source
    .slice(start, end)
    .replace(/\/\*[\s\S]*?\*\//g, "")
    .replace(/^\s*\/\/.*$/gm, "");
  return [...body.matchAll(/^ {2}(?:"([^"]+)"|([^\s:"]+)):/gm)].map((match) => match[1] ?? match[2]);
};

export const duplicatesIn = (values) => {
  const seen = new Set();
  const duplicates = new Set();
  values.forEach((value) => {
    if (seen.has(value)) duplicates.add(value);
    seen.add(value);
  });
  return [...duplicates];
};

// ---------------------------------------------------------------------------
// USFM
// ---------------------------------------------------------------------------

/**
 * Reads the book id from the `\id` line, the highest verse number of each
 * chapter, and how many `\v` markers the book has.
 */
export const readUsfmBook = (text) => {
  const id = /^\\id (\S+)/m.exec(text)?.[1] ?? null;
  const counts = [];
  let verseCount = 0;
  let chapter = 0;
  text.split(/\r?\n/).forEach((line) => {
    const chapterMatch = /^\\c (\d+)/.exec(line);
    if (chapterMatch) {
      chapter = Number(chapterMatch[1]);
      counts[chapter - 1] = 0;
      return;
    }
    for (const verseMatch of line.matchAll(/\\v (\d+)/g)) {
      if (chapter === 0) continue;
      verseCount += 1;
      counts[chapter - 1] = Math.max(counts[chapter - 1], Number(verseMatch[1]));
    }
  });
  return { id, chapterVerseCounts: counts, verseCount };
};
