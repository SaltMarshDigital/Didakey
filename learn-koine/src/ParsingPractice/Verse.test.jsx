import { useState as useStateHarness } from "react";
import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { MemoryRouter } from "react-router-dom";
import { configureStore } from "@reduxjs/toolkit";
import verseReducer from "../features/verseSlice";
import wordReducer, { setWord } from "../features/wordSlice";
import countReducer from "../features/countSlice";
import parsingReducer from "../features/parsingSlice";
import verbReducer from "../features/verbSlice";
import scoreReducer from "../features/scoreSlice";
import { clearContentApiMemo } from "../api/contentApi";
import books from "../test/fixtures/content-api/books.json";
import matt11 from "../test/fixtures/content-api/verse-Matt.1.1.json";
import matt82 from "../test/fixtures/content-api/verse-Matt.8.2.json";
import john15 from "../test/fixtures/content-api/verse-John.1.5.json";
import Verse, { pathForVerse, referenceFromPath } from "./Verse.jsx";
import { ArticleGrid } from "./ArticleGrid.jsx";
import { chaptersOf, toReference, versesOf } from "./PickVerse.jsx";
import { toLegacyWord } from "./legacyWord";

vi.mock("../AuthContext.jsx", () => ({
  useAuth: () => ({ user: null, loading: false }),
}));

const makeStore = () =>
  configureStore({
    reducer: {
      verse: verseReducer,
      word: wordReducer,
      count: countReducer,
      parsing: parsingReducer,
      verb: verbReducer,
      score: scoreReducer,
    },
  });

const json = (body) =>
  new Response(JSON.stringify(body), {
    status: 200,
    headers: { "Content-Type": "application/json" },
  });

const problem = (status, body, headers = {}) =>
  new Response(JSON.stringify({ status, ...body }), {
    status,
    headers: { "Content-Type": "application/problem+json", ...headers },
  });

// Routes content API calls to handlers by path; `verses` handles verse and
// random-verse requests and may be swapped by a test.
function mockApi(verses) {
  const fetchMock = vi.fn(async (url) => {
    const { pathname } = new URL(url);
    if (pathname.endsWith("/v1/books")) return json(books);
    if (pathname.includes("/v1/grammar/word-lists/")) {
      return json({ wordList: {}, items: [] });
    }
    if (pathname.includes("/v1/verses/")) return verses(pathname, url);
    throw new Error(`unexpected request ${url}`);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function renderVerse(path) {
  window.history.replaceState({}, "", path);
  const store = makeStore();
  render(
    <Provider store={store}>
      <MemoryRouter>
        <Verse />
      </MemoryRouter>
    </Provider>,
  );
  return store;
}

beforeEach(() => {
  clearContentApiMemo();
  vi.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.useRealTimers();
});

describe("Parsing Practice verse loading", () => {
  it("shows a loading state, then the verse's words with their punctuation", async () => {
    let resolveVerse;
    const fetchMock = mockApi(
      () => new Promise((resolve) => (resolveVerse = () => resolve(json(matt11)))),
    );
    renderVerse("/parsing-verse/Matthew-1-1");

    expect(await screen.findByText("Loading verse…")).toBeInTheDocument();
    const verseCall = fetchMock.mock.calls.find(([u]) => u.includes("/verses/"));
    expect(new URL(verseCall[0]).pathname).toMatch(/\/v1\/verses\/Matthew\.1\.1$/);

    await act(async () => resolveVerse());
    expect(await screen.findByText("˚Χριστοῦ,")).toBeInTheDocument();
    expect(screen.getByText("Βίβλος")).toBeInTheDocument();
    expect(screen.getByText("Ἀβραάμ:")).toBeInTheDocument();
    expect(screen.queryByText("Loading verse…")).not.toBeInTheDocument();
    expect(screen.getByText("Μαθθαῖον 1:01")).toBeInTheDocument();
  });

  it("loads a random verse at /parsing-verse/", async () => {
    const fetchMock = mockApi(() => json({ contentVersion: 1, excludeIgnored: false, ...john15 }));
    renderVerse("/parsing-verse/");
    expect(await screen.findByText("φῶς")).toBeInTheDocument();
    const urls = fetchMock.mock.calls.map(([u]) => new URL(u).pathname);
    expect(urls.some((p) => p.endsWith("/v1/verses/random"))).toBe(true);
  });

  it("offers a retry after a network error, and the retry loads the verse", async () => {
    let fail = true;
    mockApi(() => {
      if (fail) return Promise.reject(new TypeError("Failed to fetch"));
      return Promise.resolve(json(matt11));
    });
    renderVerse("/parsing-verse/Matthew-1-1");

    const alert = await screen.findByRole("alert");
    expect(within(alert).getByText("Couldn't load this verse.")).toBeInTheDocument();
    fail = false;
    fireEvent.click(within(alert).getByRole("button", { name: "Retry" }));
    expect(await screen.findByText("Βίβλος")).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("says the content is not available yet on 503", async () => {
    mockApi(() =>
      problem(503, {
        type: "content-unavailable",
        title: "Content not available",
        detail: "Content has not been loaded yet.",
      }),
    );
    renderVerse("/parsing-verse/Matthew-1-1");

    const alert = await screen.findByRole("alert");
    expect(alert).toHaveTextContent("The Greek text is not available yet.");
    expect(within(alert).getByRole("button", { name: "Retry" })).toBeEnabled();
    // The rest of the page still renders.
    expect(screen.getByText("Random Verse")).toBeInTheDocument();
  });

  it("shows the message and offers a random verse for an omitted verse", async () => {
    mockApi((pathname) => {
      if (pathname.endsWith("/random")) {
        return json({ contentVersion: 1, excludeIgnored: false, ...matt82 });
      }
      return problem(404, {
        type: "verse-omitted",
        title: "Verse not in this edition",
        detail: "Matthew 17:21 is not part of the Statistical Restoration text.",
      });
    });
    renderVerse("/parsing-verse/Matthew-17-21");

    const alert = await screen.findByRole("alert");
    expect(alert).toHaveTextContent(
      "Matthew 17:21 is not part of the Statistical Restoration text.",
    );
    expect(within(alert).queryByRole("button", { name: "Retry" })).toBeNull();
    fireEvent.click(within(alert).getByRole("button", { name: "Random verse" }));
    expect(await screen.findByText("λεπρὸς")).toBeInTheDocument();
  });

  it("waits for Retry-After before a rate-limited retry", async () => {
    mockApi(() =>
      problem(429, { type: "rate-limited", title: "Too many requests" }, { "Retry-After": "3" }),
    );
    renderVerse("/parsing-verse/Matthew-1-1");
    const alert = await screen.findByRole("alert");
    const button = within(alert).getByRole("button", { name: "Retry in 3s" });
    expect(button).toBeDisabled();
  });
});

describe("verse references and menus", () => {
  it("reads verse URLs in the forms the app writes and accepts", () => {
    expect(referenceFromPath("/parsing-verse/Matthew-1-1")).toBe("Matthew.1.1");
    expect(referenceFromPath("/parsing-verse/Matthew-01-01")).toBe("Matthew.1.1");
    expect(referenceFromPath("/parsing-verse/1-Corinthians-13-04")).toBe("1Corinthians.13.4");
    expect(referenceFromPath("/parsing-verse/Matthew-1-1/")).toBe("Matthew.1.1");
    expect(referenceFromPath("/parsing-verse/")).toBeNull();
    expect(referenceFromPath("/parsing-verse")).toBeNull();
    // Anything else goes to the API as typed, which explains what is wrong.
    expect(referenceFromPath("/parsing-verse/nonsense")).toBe("nonsense");
  });

  it("writes the address bar form", () => {
    expect(pathForVerse(matt11.verse)).toBe("/parsing-verse/Matthew-01-01");
    expect(
      pathForVerse({ book: { name: "1 Corinthians" }, chapter: 13, verseNumber: 4 }),
    ).toBe("/parsing-verse/1-Corinthians-13-04");
  });

  it("builds the verse menu from the books list without omitted verses", () => {
    const matthew = books.books.find((b) => b.name === "Matthew");
    expect(chaptersOf(matthew)).toHaveLength(28);
    const chapter17 = versesOf(matthew, 17);
    expect(chapter17).toContain(20);
    expect(chapter17).not.toContain(21);
    expect(chapter17).toContain(27);
    expect(chapter17).toHaveLength(26);
    expect(versesOf(matthew, "01")).toHaveLength(25);
    expect(versesOf(matthew, 99)).toEqual([]);
    expect(toReference(40, 17, 22)).toBe("40017022");
  });
});

describe("vocative case choice", () => {
  const blank = Object.fromEntries(
    ["vocative", "nominative", "genitive", "dative", "accusative", "singular", "plural",
      "masculine", "feminine", "neuter", "first", "second", "third"].map((k) => [k, "-clear"]),
  );

  function renderGrid(apiWord) {
    const store = makeStore();
    store.dispatch(setWord(toLegacyWord(apiWord)));
    const Harness = () => {
      const [grid, setGrid] = useStateHarness(blank);
      return (
        <ArticleGrid
          articleGrid={grid}
          setArticleGrid={setGrid}
          verseReference="40008002"
          wordParsingState={{}}
          setWordParsingState={() => {}}
        />
      );
    };
    render(
      <Provider store={store}>
        <Harness />
      </Provider>,
    );
    return store;
  }

  it("scores the vocative marker of a vocative noun", async () => {
    const kyrie = matt82.verse.words.find((w) => w.text === "Κύριε");
    const store = renderGrid(kyrie);
    const marker = screen.getByText("vocative");
    await act(async () => fireEvent.click(marker));
    expect(screen.getByText("vocative").className).toContain("correct");
    expect(store.getState().score.correctFound).toBe(1);
    expect(store.getState().score.currentScore).toBe(30);

    await act(async () => fireEvent.click(screen.getByText("nominative")));
    expect(screen.getByText("nominative").className).toContain("wrong");
  });

  it("shows no vocative marker for other words", () => {
    renderGrid(matt11.verse.words[0]);
    expect(screen.queryByText("vocative")).toBeNull();
  });
});
