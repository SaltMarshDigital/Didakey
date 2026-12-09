// Exports the Greek content bundled in the frontend to plain JSON seed inputs
// in content-seed/ at the repository root (plan item C2, design section 6.1).
//
//   npm run export:content-seed
//
// The output is a faithful record of what the app ships today: values are
// kept as they are in the source, except that every string is converted to
// Unicode NFC. Problems are marked on the records and summarised in
// content-seed/REPORT.md. The .NET seed command reads these files; their
// shape is documented in content-seed/README.md.
//
// This script imports modules under src/ and can only run while they exist.
// After plan item C7 deletes them, the committed JSON files are the source.

import { createServer } from "vite";
import { mkdir, readdir, readFile, writeFile } from "node:fs/promises";
import { dirname, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import {
  PARSE_SEPARATOR,
  duplicatesIn,
  extractParadigmObjects,
  extractVocabularyRaw,
  isNfc,
  markDuplicateHeadwords,
  paradigmAttributes,
  paradigmRenderOrder,
  readUsfmBook,
  slugFromName,
  sourceObjectKeys,
  toJsonText,
  toNfcDeep,
  vocabularyRecords,
  wordUsageRecord,
} from "./contentSeed/exportLib.mjs";

const scriptDir = dirname(fileURLToPath(import.meta.url));
const projectRoot = resolve(scriptDir, "..");
const repoRoot = resolve(projectRoot, "..");
const outputDir = resolve(repoRoot, "content-seed");
const usfmDir = resolve(repoRoot, "SR-usfm");
const FORMAT_VERSION = 1;

const readSource = (path) => readFile(resolve(projectRoot, path), "utf8");

// English book name (as in PickVerse.jsx `newTestament`) → USFM book id.
// Verified below against the `\id` line of every file in SR-usfm/.
const usfmIdByBookName = {
  Matthew: "MAT", Mark: "MRK", Luke: "LUK", John: "JHN", Acts: "ACT",
  Romans: "ROM", "1 Corinthians": "1CO", "2 Corinthians": "2CO",
  Galatians: "GAL", Ephesians: "EPH", Philippians: "PHP", Colossians: "COL",
  "1 Thessalonians": "1TH", "2 Thessalonians": "2TH", "1 Timothy": "1TI",
  "2 Timothy": "2TI", Titus: "TIT", Philemon: "PHM", Hebrews: "HEB",
  James: "JAS", "1 Peter": "1PE", "2 Peter": "2PE", "1 John": "1JN",
  "2 John": "2JN", "3 John": "3JN", Jude: "JUD", Revelation: "REV",
};

const wordListSources = [
  { id: "articles", file: "src/greek_text/greekArticles.js", exportName: "greekArticles" },
  { id: "pronouns", file: "src/greek_text/greekPronouns.js", exportName: "greekPronouns" },
  { id: "prepositions", file: "src/greek_text/greekPrepositions.js", exportName: "greekPrepositions" },
  { id: "conjunctions", file: "src/greek_text/greekConjunctions.js", exportName: "greekConjunctions" },
  { id: "adverbs", file: "src/greek_text/greekAdverbs.js", exportName: "greekAdverbs" },
  { id: "interjections", file: "src/greek_text/greekInterjections.js", exportName: "greekInterjections" },
];

// ---------------------------------------------------------------------------
// Load modules through Vite, as scripts/generateBookRareWords.mjs does.
// ---------------------------------------------------------------------------

const viteServer = await createServer({
  root: projectRoot,
  logLevel: "error",
  server: { middlewareMode: true, hmr: false, ws: false },
  optimizeDeps: { noDiscovery: true, include: [] },
  appType: "custom",
});
let modules;
try {
  modules = {
    lexicon: await viteServer.ssrLoadModule("/src/greek_text/greekLexiconObject.js"),
    vocabulary: await viteServer.ssrLoadModule("/src/greek_text/vocabularyWords.js"),
    pickVerse: await viteServer.ssrLoadModule("/src/ParsingPractice/PickVerse.jsx"),
    passageNumber: await viteServer.ssrLoadModule("/src/ParsingPractice/PassageNumber.jsx"),
    wordLists: Object.fromEntries(await Promise.all(wordListSources.map(async (list) => [
      list.id,
      (await viteServer.ssrLoadModule(`/${list.file}`))[list.exportName],
    ]))),
  };
} finally {
  await viteServer.close();
}

const report = { files: {}, notes: [] };
const note = (text) => report.notes.push(text);
const issueCounts = (records) => {
  const counts = {};
  records.forEach((record) => (record.issues || []).forEach((issue) => {
    counts[issue.code] = (counts[issue.code] || 0) + 1;
  }));
  return Object.fromEntries(Object.entries(counts).sort(([a], [b]) => a.localeCompare(b)));
};

// ---------------------------------------------------------------------------
// word-usages.json
// ---------------------------------------------------------------------------

const { wordUsages } = modules.lexicon;
const lexiconSource = await readSource("src/greek_text/greekLexiconObject.js");
const lexiconSourceKeys = sourceObjectKeys(lexiconSource, "wordUsages");
const lexiconSourceDuplicates = duplicatesIn(lexiconSourceKeys);
if (lexiconSourceKeys.length !== Object.keys(wordUsages).length + lexiconSourceDuplicates.length) {
  note(`wordUsages: the source text has ${lexiconSourceKeys.length} key lines but the module has ${Object.keys(wordUsages).length} keys; the key scan may be wrong.`);
}

const wordUsageRecords = Object.entries(wordUsages).map(([form, entry]) => wordUsageRecord(form, entry));
wordUsageRecords.forEach((record) => {
  if (record.issues?.some((issue) => issue.code === "parse-split")) return;
  if (`${record.code}${PARSE_SEPARATOR}${record.description}` !== wordUsages[record.form].parse) {
    throw new Error(`Split of ${record.form} does not reproduce its parse string.`);
  }
});
const nonNfcLexiconKeys = wordUsageRecords.filter((record) => !isNfc(record.form)).map((record) => record.form);
const wordUsagesNfc = { changed: 0 };
const wordUsageRecordsNfc = toNfcDeep(wordUsageRecords, wordUsagesNfc);
// Keys that become equal after NFC would collide in a unique index.
const wordUsageNfcCollisions = markDuplicateHeadwords(
  wordUsageRecordsNfc.map((record, index) => Object.assign(record, { line: index + 1 })),
  (record) => record.form,
  "duplicate-form-after-nfc",
);
wordUsageRecordsNfc.forEach((record) => {
  delete record.line;
  if (!record.duplicateLines) return;
  // For word usages the "lines" are 1-based positions in the entries array.
  record.duplicatePositions = record.duplicateLines;
  delete record.duplicateLines;
  record.issues.forEach((issue) => {
    if (issue.code === "duplicate-form-after-nfc") {
      issue.detail = `form is identical after NFC to the entries at positions ${record.duplicatePositions.join(", ")}; the app keeps them as separate keys`;
    }
  });
});

const distinctGn = new Set(wordUsageRecords.map((record) => record.gn));
const distinctCodes = new Set(wordUsageRecords.map((record) => record.code).filter(Boolean));
const capitalisedKeys = wordUsageRecords.filter((record) => record.form !== record.form.toLocaleLowerCase("el")).length;
const gnWithLeadingZero = wordUsageRecords.filter((record) => /^G0\d/.test(record.gn ?? "")).length;
const gnMalformed = wordUsageRecords.filter((record) => !/^G\d+$/.test(record.gn ?? "")).map((record) => `${record.form} (${JSON.stringify(record.gn)})`);
const descriptionTypos = ["Vocativee", "NUmerical", "Indiclinable"].map((typo) => [
  typo,
  wordUsageRecords.filter((record) => record.description?.includes(typo)).length,
]);

report.files["word-usages.json"] = {
  records: wordUsageRecordsNfc.length,
  nfcChanges: wordUsagesNfc.changed,
  issues: issueCounts(wordUsageRecordsNfc),
  details: [
    `${distinctGn.size} distinct GN values; ${distinctCodes.size} distinct parse codes; ${capitalisedKeys} keys contain an upper-case letter.`,
    `${nonNfcLexiconKeys.length} keys are not NFC: ${nonNfcLexiconKeys.join(", ") || "none"}.`,
    `${wordUsageNfcCollisions} keys collide with another key after NFC.`,
    `Duplicate keys in the source text (silently collapsed by JavaScript): ${lexiconSourceDuplicates.length}.`,
    `GN values with a leading zero (G0197 style; most have none, e.g. G2): ${gnWithLeadingZero}. GN values not matching G<digits>: ${gnMalformed.length}${gnMalformed.length ? ` (${gnMalformed.join(", ")})` : ""}.`,
    `Description typos kept as in the source: ${descriptionTypos.map(([typo, count]) => `"${typo}" ×${count}`).join(", ")}.`,
  ],
  flagged: wordUsageRecordsNfc
    .filter((record) => record.issues)
    .map((record) => `${record.form}: ${record.issues.map((issue) => issue.code).join(", ")}${record.issues.some((issue) => issue.code.endsWith("whitespace")) ? ` (${JSON.stringify(record.issues.some((issue) => issue.code === "parse-whitespace") ? record.description : record.gloss)})` : ""}`),
};

const wordUsagesDocument = {
  formatVersion: FORMAT_VERSION,
  source: "learn-koine/src/greek_text/greekLexiconObject.js (export wordUsages)",
  count: wordUsageRecordsNfc.length,
  entries: wordUsageRecordsNfc,
};

// ---------------------------------------------------------------------------
// vocabulary.json
// ---------------------------------------------------------------------------

const vocabularySource = await readSource("src/greek_text/vocabularyWords.js");
const { raw: vocabularyRaw, firstLine } = extractVocabularyRaw(vocabularySource);
const vocabularyRecordsRaw = vocabularyRecords(vocabularyRaw, firstLine);

// Self-check: rebuilding vocabListObj from the records must give exactly what
// the app imports, so the records describe the shipped data.
const rebuilt = {};
vocabularyRecordsRaw.forEach((record) => {
  const fields = (record.raw ?? `${record.headword}\t${record.gloss}\t${record.frequency}`).split("\t");
  rebuilt[fields[0]] = { english: fields[1], frequency: fields[2] };
});
const shipped = modules.vocabulary.vocabListObj;
if (JSON.stringify(rebuilt) !== JSON.stringify(shipped)) {
  throw new Error("Vocabulary records do not reproduce vocabListObj; the line parser is wrong.");
}

const vocabularyNonNfcLines = vocabularyRaw.split("\n").filter((line) => !isNfc(line)).length;
const vocabularyNfc = { changed: 0 };
const vocabularyRecordsNfc = toNfcDeep(vocabularyRecordsRaw, vocabularyNfc);
// Headwords that are different strings today but equal after NFC.
const rawDuplicateKeys = new Set(duplicatesIn(vocabularyRecordsRaw.map((record) => record.headword)));
const nfcOnlyGroups = new Map();
vocabularyRecordsNfc.forEach((record, index) => {
  const rawHeadword = vocabularyRecordsRaw[index].headword;
  if (rawDuplicateKeys.has(rawHeadword)) return;
  if (!nfcOnlyGroups.has(record.headword)) nfcOnlyGroups.set(record.headword, []);
  nfcOnlyGroups.get(record.headword).push(record);
});
let vocabularyNfcCollisions = 0;
nfcOnlyGroups.forEach((group) => {
  if (group.length < 2) return;
  vocabularyNfcCollisions += 1;
  const lines = group.map((record) => record.line);
  group.forEach((record) => {
    record.duplicateLines = lines;
    record.issues = record.issues || [];
    record.issues.push({
      code: "duplicate-headword-after-nfc",
      detail: `headword equals the one on lines ${lines.join(", ")} after NFC; the app keeps them as separate keys`,
    });
  });
});
const vocabularyDuplicateGroups = [...rawDuplicateKeys].map((headword) => {
  const lines = vocabularyRecordsRaw.filter((record) => record.headword === headword).map((record) => record.line);
  return `${headword.normalize("NFC")} (lines ${lines.join(", ")})`;
});
const vocabularyHeadwordsDistinct = new Set(vocabularyRecordsRaw.map((record) => record.headword)).size;
const glossWithOuterWhitespace = vocabularyRecordsRaw.filter((record) => record.gloss !== null && record.gloss !== record.gloss.trim()).length;

report.files["vocabulary.json"] = {
  records: vocabularyRecordsNfc.length,
  nfcChanges: vocabularyNfc.changed,
  issues: issueCounts(vocabularyRecordsNfc),
  details: [
    `${vocabularyHeadwordsDistinct} distinct headwords as the app sees them (vocabListObj has ${Object.keys(shipped).length} keys).`,
    `${vocabularyNonNfcLines} lines are not NFC.`,
    `${rawDuplicateKeys.size} headwords occur more than once: ${vocabularyDuplicateGroups.join("; ")}. The app keeps the last occurrence's gloss and frequency; every line is kept in the export.`,
    `${vocabularyNfcCollisions} further headwords become equal only after NFC.`,
    `${glossWithOuterWhitespace} glosses have leading or trailing whitespace (kept; the seed trims).`,
  ],
  flagged: vocabularyRecordsNfc
    .filter((record) => record.issues)
    .map((record) => `line ${record.line} ${JSON.stringify(record.raw ?? record.headword)}: ${record.issues.map((issue) => issue.code).join(", ")}`),
};

const vocabularyDocument = {
  formatVersion: FORMAT_VERSION,
  source: "learn-koine/src/greek_text/vocabularyWords.js (template string vocabListRaw)",
  count: vocabularyRecordsNfc.length,
  entries: vocabularyRecordsNfc,
};

// ---------------------------------------------------------------------------
// word-lists.json
// ---------------------------------------------------------------------------

const lexiconFormsNfc = new Set(wordUsageRecordsNfc.map((record) => record.form));
const wordListsNfc = { changed: 0 };
const wordListDetails = [];
const wordListFlagged = [];
const wordLists = [];
for (const list of wordListSources) {
  const value = modules.wordLists[list.id];
  const sourceKeys = sourceObjectKeys(await readSource(list.file), list.exportName);
  const sourceDuplicates = duplicatesIn(sourceKeys);
  if (sourceKeys.length !== Object.keys(value).length + sourceDuplicates.length) {
    note(`${list.id}: the source text has ${sourceKeys.length} key lines but the module has ${Object.keys(value).length} keys; the key scan may be wrong.`);
  }
  const items = Object.entries(value).map(([form, itemValue], index) => ({ sortOrder: index + 1, form, value: itemValue }));
  const valueTypes = [...new Set(items.map((item) => (Array.isArray(item.value) ? "array" : typeof item.value)))];
  const fieldNames = [...new Set(items.flatMap((item) => (item.value && typeof item.value === "object" ? Object.keys(item.value) : [])))];
  const itemsNfc = toNfcDeep(items, wordListsNfc);
  const nfcDuplicates = duplicatesIn(itemsNfc.map((item) => item.form));
  itemsNfc.forEach((item) => {
    if (!nfcDuplicates.includes(item.form)) return;
    item.issues = [{ code: "duplicate-form-after-nfc", detail: "another item of this list has the same form after NFC" }];
    wordListFlagged.push(`${list.id}: ${item.form}: duplicate-form-after-nfc`);
  });
  const notInLexicon = itemsNfc.filter((item) => !lexiconFormsNfc.has(item.form)).map((item) => item.form);
  wordListDetails.push(
    `${list.id}: ${itemsNfc.length} items, value type ${valueTypes.join("/")}${fieldNames.length ? ` with fields ${fieldNames.join(", ")}` : ""}; ${sourceDuplicates.length} duplicate keys in the source; ${notInLexicon.length} forms are not wordUsages keys${notInLexicon.length && notInLexicon.length <= 15 ? ` (${notInLexicon.join(", ")})` : ""}.`,
  );
  wordLists.push({
    id: list.id,
    source: `learn-koine/${list.file} (export ${list.exportName})`,
    valueType: valueTypes.length === 1 ? valueTypes[0] : valueTypes.join("|"),
    count: itemsNfc.length,
    items: itemsNfc,
  });
}

report.files["word-lists.json"] = {
  records: wordLists.reduce((total, list) => total + list.count, 0),
  nfcChanges: wordListsNfc.changed,
  issues: issueCounts(wordLists.flatMap((list) => list.items)),
  details: wordListDetails,
  flagged: wordListFlagged,
};

const wordListsDocument = { formatVersion: FORMAT_VERSION, lists: wordLists };

// ---------------------------------------------------------------------------
// paradigms.json
// ---------------------------------------------------------------------------

const helpToolSource = await readSource("src/HelpTool.jsx");
const { styles: segmentStyles, paradigms: paradigmObjects } = extractParadigmObjects(helpToolSource);
const renderOrder = paradigmRenderOrder(helpToolSource);
const paradigmFlagged = [];
const definedNotRendered = paradigmObjects.filter((paradigm) => !renderOrder.includes(paradigm.identifier));
const renderedNotDefined = renderOrder.filter((identifier) => !paradigmObjects.some((paradigm) => paradigm.identifier === identifier));
if (renderedNotDefined.length > 0) throw new Error(`HelpTabs renders paradigms that were not extracted: ${renderedNotDefined.join(", ")}`);
definedNotRendered.forEach((paradigm) => paradigmFlagged.push(`${paradigm.identifier}: defined but not rendered by HelpTabs`));

const paradigmRecords = paradigmObjects.map((paradigm) => {
  const attributes = paradigmAttributes(paradigm.name);
  if (!attributes) paradigmFlagged.push(`${paradigm.identifier}: tense/voice/mood could not be read from the name "${paradigm.name}"`);
  if (paradigm.cells.length !== 6) paradigmFlagged.push(`${paradigm.identifier}: ${paradigm.cells.length} cells, expected 6`);
  const renderIndex = renderOrder.indexOf(paradigm.identifier);
  return {
    id: slugFromName(paradigm.name),
    sourceIdentifier: paradigm.identifier,
    name: paradigm.name,
    kind: "verb",
    tense: attributes?.tense ?? null,
    isSecondForm: attributes?.isSecondForm ?? false,
    voice: attributes?.voice ?? null,
    mood: attributes?.mood ?? null,
    rowAxis: "person",
    columnAxis: "number",
    sortOrder: renderIndex < 0 ? null : renderIndex + 1,
    cells: paradigm.cells,
  };
}).sort((a, b) => (a.sortOrder ?? Infinity) - (b.sortOrder ?? Infinity));

const duplicateParadigmIds = duplicatesIn(paradigmRecords.map((paradigm) => paradigm.id));
if (duplicateParadigmIds.length > 0) throw new Error(`Paradigm ids are not unique: ${duplicateParadigmIds.join(", ")}`);

const paradigmsNfc = { changed: 0 };
const paradigmRecordsNfc = toNfcDeep(paradigmRecords, paradigmsNfc);
const cellCount = paradigmRecordsNfc.reduce((total, paradigm) => total + paradigm.cells.length, 0);
const blankCells = paradigmRecordsNfc.reduce((total, paradigm) => total + paradigm.cells.filter((cell) => cell.isBlank).length, 0);
const segmentTypeCounts = {};
paradigmRecordsNfc.forEach((paradigm) => paradigm.cells.forEach((cell) => cell.segments.forEach((segment) => {
  segmentTypeCounts[segment.type] = (segmentTypeCounts[segment.type] || 0) + 1;
})));
const cellsWithoutStem = paradigmRecordsNfc.flatMap((paradigm) => paradigm.cells
  .filter((cell) => !cell.isBlank && !cell.segments.some((segment) => segment.type === "stem"))
  .map((cell) => `${paradigm.sourceIdentifier}.${cell.sourceKey}`));
cellsWithoutStem.forEach((cell) => paradigmFlagged.push(`${cell}: no stem segment`));
const stemsWithFormative = paradigmRecordsNfc.flatMap((paradigm) => paradigm.cells
  .filter((cell) => cell.segments.some((segment) => segment.type === "stem" && /σ$/.test(segment.text)))
  .map((cell) => `${paradigm.sourceIdentifier}.${cell.sourceKey} (${cell.segments.map((segment) => segment.text).join("·")})`));

report.files["paradigms.json"] = {
  records: paradigmRecordsNfc.length,
  nfcChanges: paradigmsNfc.changed,
  issues: {},
  details: [
    `${paradigmRecordsNfc.length} tables, ${cellCount} cells (${blankCells} blank "—" cells in the imperative tables, first person).`,
    `Style constants mapped to segment types: ${Object.entries(segmentStyles).map(([style, type]) => `${style} → ${type}`).join(", ")}; unstyled text → stem.`,
    `Segments by type: ${Object.entries(segmentTypeCounts).sort(([a], [b]) => a.localeCompare(b)).map(([type, count]) => `${type} ${count}`).join(", ")}.`,
    `sortOrder is the order HelpTabs renders the tables (Tips tab), not the order they are defined in the file.`,
    `Segment boundaries are kept as styled, even where they are inconsistent: ${stemsWithFormative.length} cells put the tense formative σ in the unstyled stem instead of the ending: ${stemsWithFormative.join(", ") || "none"}.`,
  ],
  flagged: paradigmFlagged,
};

const paradigmsDocument = {
  formatVersion: FORMAT_VERSION,
  source: "learn-koine/src/HelpTool.jsx (paradigm objects rendered by HelpTabs)",
  count: paradigmRecordsNfc.length,
  cellCount,
  paradigms: paradigmRecordsNfc,
};

// ---------------------------------------------------------------------------
// books.json
// ---------------------------------------------------------------------------

const { newTestament } = modules.pickVerse;
const { books: greekShortTitles } = modules.passageNumber;
const usfmFiles = (await readdir(usfmDir)).filter((file) => file.endsWith(".usfm")).sort();
const usfmById = new Map();
for (const file of usfmFiles) {
  const book = readUsfmBook(await readFile(resolve(usfmDir, file), "utf8"));
  if (!book.id) throw new Error(`${file} has no \\id line.`);
  if (usfmById.has(book.id)) throw new Error(`USFM id ${book.id} appears in more than one file.`);
  usfmById.set(book.id, { file, ...book });
}
const bookFlagged = [];
const bookRecords = Object.entries(newTestament).map(([name, entry]) => {
  const usfmId = usfmIdByBookName[name];
  if (!usfmId) throw new Error(`No USFM id known for book name ${name}.`);
  const usfm = usfmById.get(usfmId);
  if (!usfm) throw new Error(`No file in SR-usfm/ has \\id ${usfmId} (${name}).`);
  const shortTitle = greekShortTitles[entry.code - 40];
  if (shortTitle === undefined) throw new Error(`PassageNumber books has no title at index ${entry.code - 40} (${name}).`);
  const bundled = entry.chapterVerseIndex;
  if (bundled.length !== usfm.chapterVerseCounts.length) {
    bookFlagged.push(`${name}: ${bundled.length} chapters in newTestament, ${usfm.chapterVerseCounts.length} in ${usfm.file}`);
  }
  bundled.forEach((count, index) => {
    const usfmCount = usfm.chapterVerseCounts[index];
    if (count !== usfmCount) bookFlagged.push(`${name} ${index + 1}: newTestament says ${count} verses, highest \\v in ${usfm.file} is ${usfmCount}`);
  });
  return {
    id: entry.code,
    usfmCode: usfmId,
    usfmFile: usfm.file,
    name,
    greekShortTitle: shortTitle,
    sortOrder: entry.code - 39,
    chapterVerseCounts: bundled,
  };
}).sort((a, b) => a.id - b.id);
const extraEntries = Object.values(newTestament).filter((entry) => Object.keys(entry).some((key) => !["code", "chapterVerseIndex"].includes(key)));
if (extraEntries.length > 0) note(`books: ${extraEntries.length} newTestament entries have fields other than code and chapterVerseIndex; they were not exported.`);
if (greekShortTitles.length !== bookRecords.length) bookFlagged.push(`PassageNumber books has ${greekShortTitles.length} titles for ${bookRecords.length} books`);
const unusedUsfm = [...usfmById.keys()].filter((id) => !bookRecords.some((book) => book.usfmCode === id));
unusedUsfm.forEach((id) => bookFlagged.push(`SR-usfm book ${id} has no newTestament entry`));
const codes = bookRecords.map((book) => book.id);
if (codes.some((code, index) => code !== 40 + index)) bookFlagged.push(`legacy codes are not 40…66 in order: ${codes.join(", ")}`);
const ordinalTitles = greekShortTitles.filter((title) => /[άβγ]´?$/.test(title));

const booksNfc = { changed: 0 };
const bookRecordsNfc = toNfcDeep(bookRecords, booksNfc);
const verseTotal = bookRecords.reduce((total, book) => total + book.chapterVerseCounts.reduce((sum, count) => sum + count, 0), 0);
const chapterTotal = bookRecords.reduce((total, book) => total + book.chapterVerseCounts.length, 0);
const usfmVerseMarkers = [...usfmById.values()].reduce((total, book) => total + book.verseCount, 0);
const usfmHighestVerseTotal = [...usfmById.values()].reduce((total, book) => total + book.chapterVerseCounts.reduce((sum, count) => sum + count, 0), 0);

report.files["books.json"] = {
  records: bookRecordsNfc.length,
  nfcChanges: booksNfc.changed,
  issues: {},
  details: [
    `${chapterTotal} chapters; chapterVerseIndex adds up to ${verseTotal} verses. It holds the highest verse number of each chapter, not how many verses exist: the bundled text and SR-usfm/ have 7,914 verses (SR-usfm/: ${usfmVerseMarkers} \\v markers, highest numbers add up to ${usfmHighestVerseTotal}) because some verse numbers are absent from the text (for example Matthew 17:21). Menus built from chapterVerseIndex therefore offer verse numbers that have no text.`,
    `chapterVerseCounts differs from the highest \\v number in SR-usfm/ in ${bookFlagged.filter((item) => item.includes("highest")).length} chapters (listed below). They are exported as in the app; the seed derives verse counts from the USFM.`,
    `USFM ids read from the \\id line of each of the ${usfmFiles.length} files in SR-usfm/ (file numbers run 41–67, one higher than the legacy codes, so they are not used).`,
    `Short Greek titles with an ordinal are written inconsistently (kept as in the source): ${ordinalTitles.map((title) => JSON.stringify(title)).join(", ")}. "ά" is alpha with an accent, while "β´" and "γ´" use U+00B4 ACUTE ACCENT as a numeral sign; neither is the Greek numeral sign U+0374.`,
    `All 27 short titles are already NFC (the "ά" is U+03AC).`,
  ],
  flagged: bookFlagged,
};

const booksDocument = {
  formatVersion: FORMAT_VERSION,
  source: "learn-koine/src/ParsingPractice/PickVerse.jsx (newTestament), learn-koine/src/ParsingPractice/PassageNumber.jsx (books), SR-usfm/*.usfm (\\id)",
  count: bookRecordsNfc.length,
  books: bookRecordsNfc,
};

// ---------------------------------------------------------------------------
// Write files and the report
// ---------------------------------------------------------------------------

const designCounts = {
  "word-usages.json": "19,393 entries, 5,391 distinct GN, 1,057 distinct codes, 2,002 capitalised keys, 5 non-NFC keys",
  "vocabulary.json": "5,411 lines, 5,403 distinct headwords, 8 duplicates, 1 broken line, 1,635 non-NFC lines",
  "word-lists.json": "929 items: articles 47, pronouns 371, prepositions 103, conjunctions 104, adverbs 292, interjections 12",
  "paradigms.json": "23 tables, 138 cells",
  "books.json": "27 books",
};

const renderReport = () => {
  const lines = [
    "# Content seed export report",
    "",
    "Generated by `npm run export:content-seed` (`learn-koine/scripts/exportContentSeed.mjs`). Do not edit by hand.",
    "Design reference: `learn-koine/docs/design/content-schema.md`, sections 1.1, 1.5 and 6.",
    "",
    "## Summary",
    "",
    "| File | Records | Strings changed by NFC | Records with issues, by issue code | Design (section 1.1 / 1.5) |",
    "| --- | --- | --- | --- | --- |",
  ];
  Object.entries(report.files).forEach(([file, data]) => {
    const issues = Object.entries(data.issues).map(([code, count]) => `${code}: ${count}`).join(", ") || "none";
    lines.push(`| \`${file}\` | ${data.records.toLocaleString("en-US")} | ${data.nfcChanges.toLocaleString("en-US")} | ${issues} | ${designCounts[file]} |`);
  });
  lines.push("", "\"Strings changed by NFC\" counts every string value or object key in the file whose NFC form differs from the source.", "");
  Object.entries(report.files).forEach(([file, data]) => {
    lines.push(`## \`${file}\``, "");
    data.details.forEach((detail) => lines.push(`- ${detail}`));
    lines.push("");
    if (data.flagged.length > 0) {
      lines.push(`Flagged (${data.flagged.length}):`, "");
      data.flagged.forEach((item) => lines.push(`- ${item}`));
      lines.push("");
    }
  });
  if (report.notes.length > 0) {
    lines.push("## Notes", "");
    report.notes.forEach((item) => lines.push(`- ${item}`));
    lines.push("");
  }
  return `${lines.join("\n").trimEnd()}\n`;
};

await mkdir(outputDir, { recursive: true });
const outputs = [
  ["word-usages.json", wordUsagesDocument],
  ["vocabulary.json", vocabularyDocument],
  ["word-lists.json", wordListsDocument],
  ["paradigms.json", paradigmsDocument],
  ["books.json", booksDocument],
];
for (const [file, document] of outputs) {
  await writeFile(resolve(outputDir, file), toJsonText(document));
}
const reportText = renderReport();
await writeFile(resolve(outputDir, "REPORT.md"), reportText);
process.stdout.write(reportText);
