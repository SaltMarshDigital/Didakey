import {
  CONTENT_API_BASE,
  ContentApiError,
  buildContentUrl,
  clearContentApiMemo,
  contentApi,
  isAbortError,
  request,
} from "./contentApi";

const json = (body, init = {}) =>
  new Response(JSON.stringify(body), {
    status: 200,
    headers: { "Content-Type": "application/json" },
    ...init,
  });

const problem = (status, body, headers = {}) =>
  new Response(JSON.stringify({ status, ...body }), {
    status,
    headers: { "Content-Type": "application/problem+json", ...headers },
  });

let fetchMock;

beforeEach(() => {
  clearContentApiMemo();
  fetchMock = vi.fn();
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("buildContentUrl", () => {
  it("puts paths under /v1 of the API base", () => {
    expect(CONTENT_API_BASE).toMatch(/\/api\/v1$/);
    expect(buildContentUrl("/books")).toBe(`${CONTENT_API_BASE}/books`);
  });

  it("sorts keys, repeats and sorts array values, and drops empty values", () => {
    expect(
      buildContentUrl("/verses/random", {
        include: undefined,
        exclude: ["43001005", "40001001", "40001001"],
        book: "MAT",
        chapter: null,
        minWords: "",
      }),
    ).toBe(
      `${CONTENT_API_BASE}/verses/random?book=MAT&exclude=40001001&exclude=43001005`,
    );
  });

  it("gives equal queries the same URL whatever the order", () => {
    expect(buildContentUrl("/x", { b: ["2", "1"], a: "z" })).toBe(
      buildContentUrl("/x", { a: "z", b: ["1", "2"] }),
    );
  });
});

describe("contentApi calls", () => {
  it("getVerse encodes the reference and sends no Authorization header", async () => {
    fetchMock.mockResolvedValue(json({ contentVersion: 1, verse: { ref: "40001001" } }));
    const body = await contentApi.getVerse("Matt.1.1");
    expect(body.verse.ref).toBe("40001001");
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toBe(`${CONTENT_API_BASE}/verses/Matt.1.1`);
    expect(init.headers.Authorization).toBeUndefined();
    expect(init.method).toBe("GET");
  });

  it("getVerse passes include only when it is not the default", async () => {
    fetchMock.mockImplementation(() => Promise.resolve(json({ verse: {} })));
    await contentApi.getVerse("1 Cor.1.1", { include: "text" });
    expect(fetchMock.mock.calls[0][0]).toBe(
      `${CONTENT_API_BASE}/verses/1%20Cor.1.1?include=text`,
    );
  });

  it("getRandomVerse sends exclude as repeated keys, at most 100", async () => {
    fetchMock.mockImplementation(() =>
      Promise.resolve(json({ excludeIgnored: false, verse: {} })),
    );
    const exclude = Array.from({ length: 120 }, (_, i) => String(40001001 + i));
    await contentApi.getRandomVerse({ exclude });
    const url = new URL(fetchMock.mock.calls[0][0]);
    expect(url.pathname).toMatch(/\/v1\/verses\/random$/);
    expect(url.searchParams.getAll("exclude")).toHaveLength(100);
    expect(url.searchParams.getAll("exclude")).not.toContain("40001001");
  });

  it("getRandomVerse is never memoised", async () => {
    fetchMock.mockImplementation(() => Promise.resolve(json({ verse: {} })));
    await contentApi.getRandomVerse();
    await contentApi.getRandomVerse();
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });
});

describe("memoisation", () => {
  it("shares one request for books between concurrent and later callers", async () => {
    fetchMock.mockImplementation(() => Promise.resolve(json({ books: [] })));
    const [a, b] = await Promise.all([contentApi.getBooks(), contentApi.getBooks()]);
    await contentApi.getBooks();
    expect(a).toBe(b);
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it("memoises each word list separately", async () => {
    fetchMock.mockImplementation((url) =>
      Promise.resolve(json({ wordList: { id: url.split("/").pop() } })),
    );
    await contentApi.getWordList("prepositions");
    await contentApi.getWordList("prepositions");
    await contentApi.getWordList("conjunctions");
    expect(fetchMock).toHaveBeenCalledTimes(2);
    expect(fetchMock.mock.calls[0][0]).toBe(
      `${CONTENT_API_BASE}/grammar/word-lists/prepositions`,
    );
  });

  it("forgets a failed request so the next call retries", async () => {
    fetchMock
      .mockResolvedValueOnce(problem(503, { type: "content-unavailable" }))
      .mockResolvedValueOnce(json({ books: [{ id: 40 }] }));
    await expect(contentApi.getBooks()).rejects.toMatchObject({
      type: "content-unavailable",
    });
    await expect(contentApi.getBooks()).resolves.toEqual({ books: [{ id: 40 }] });
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });
});

describe("error mapping", () => {
  it("maps a problem document to ContentApiError with its fields", async () => {
    fetchMock.mockResolvedValue(
      problem(404, {
        type: "verse-omitted",
        title: "Verse not in this edition",
        detail: "Matthew 17:21 is not part of the Statistical Restoration text.",
        reference: "Matt.17.21",
      }),
    );
    const error = await contentApi.getVerse("Matt.17.21").catch((e) => e);
    expect(error).toBeInstanceOf(ContentApiError);
    expect(error).toMatchObject({
      status: 404,
      type: "verse-omitted",
      title: "Verse not in this edition",
      reference: "Matt.17.21",
    });
    expect(error.message).toMatch(/Matthew 17:21/);
  });

  it("reads Retry-After for rate-limited", async () => {
    fetchMock.mockResolvedValue(
      problem(429, { type: "rate-limited", title: "Too many requests" }, { "Retry-After": "7" }),
    );
    await expect(request("/books")).rejects.toMatchObject({
      status: 429,
      type: "rate-limited",
      retryAfter: 7,
    });
  });

  it("maps 503 content-unavailable", async () => {
    fetchMock.mockResolvedValue(problem(503, { type: "content-unavailable" }));
    await expect(request("/books")).rejects.toMatchObject({
      status: 503,
      type: "content-unavailable",
    });
  });

  it("maps a non-problem error response to http-error", async () => {
    fetchMock.mockResolvedValue(
      new Response("<html>Bad gateway</html>", {
        status: 502,
        statusText: "Bad Gateway",
        headers: { "Content-Type": "text/html" },
      }),
    );
    await expect(request("/books")).rejects.toMatchObject({
      status: 502,
      type: "http-error",
    });
  });

  it("maps a network failure to network-error", async () => {
    fetchMock.mockRejectedValue(new TypeError("Failed to fetch"));
    await expect(request("/books")).rejects.toMatchObject({
      status: 0,
      type: "network-error",
    });
  });
});

describe("abort", () => {
  it("passes the signal to fetch and rethrows the abort unchanged", async () => {
    fetchMock.mockImplementation(
      (_url, { signal }) =>
        new Promise((_resolve, reject) => {
          signal.addEventListener("abort", () =>
            reject(new DOMException("The operation was aborted.", "AbortError")),
          );
        }),
    );
    const controller = new AbortController();
    const pending = contentApi.getVerse("40001001", { signal: controller.signal });
    controller.abort();
    const error = await pending.catch((e) => e);
    expect(fetchMock.mock.calls[0][1].signal).toBe(controller.signal);
    expect(error).not.toBeInstanceOf(ContentApiError);
    expect(isAbortError(error)).toBe(true);
  });
});
