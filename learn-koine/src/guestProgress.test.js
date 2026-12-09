import {
  getGuestResumeLocation,
  getGuestVerbAutoAdvance,
  getGuestVerbOptions,
  getVocabularyProgressKey,
  readVocabularyProgress,
  saveGuestResumeLocation,
  saveGuestVerbAutoAdvance,
  saveGuestVerbOptions,
  saveVocabularyProgress,
} from "./guestProgress";

describe("resume location", () => {
  it("remembers study pages", () => {
    saveGuestResumeLocation("/parsing-verse/John/1/1");
    expect(getGuestResumeLocation()).toBe("/parsing-verse/John/1/1");
  });

  it("ignores pages that are not study pages", () => {
    saveGuestResumeLocation("/about");
    expect(getGuestResumeLocation()).toBeNull();
  });
});

describe("verb settings", () => {
  it("round-trips verb options", () => {
    expect(getGuestVerbOptions()).toBeNull();
    saveGuestVerbOptions({ tense: ["present"] });
    expect(getGuestVerbOptions()).toEqual({ tense: ["present"] });
  });

  it("defaults auto-advance to on", () => {
    expect(getGuestVerbAutoAdvance()).toBe(true);
    saveGuestVerbAutoAdvance(false);
    expect(getGuestVerbAutoAdvance()).toBe(false);
  });
});

describe("vocabulary progress", () => {
  it("keeps guest and named users apart", () => {
    expect(getVocabularyProgressKey()).toBe("didakey.guest.vocabulary");
    expect(getVocabularyProgressKey("a b")).toBe(
      "didakey.user.a%20b.vocabulary",
    );
    saveVocabularyProgress(undefined, { λόγος: 2 });
    expect(readVocabularyProgress()).toEqual({ λόγος: 2 });
    expect(readVocabularyProgress("someone")).toEqual({});
  });
});
