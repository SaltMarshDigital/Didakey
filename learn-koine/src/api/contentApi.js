// Client for the public read-only content API under /api/v1 (plan item C3;
// contracts in docs/design/content-api.md, section 4; outline in section 12).
//
// - No Authorization header: content is public, and a request with one is not
//   stored by shared caches.
// - The browser HTTP cache does the caching (max-age, then ETag revalidation).
//   No localStorage copies of content.
// - Small reference responses (books, word lists) are memoised for the life of
//   the page, so concurrent callers share one request. A failed request is
//   forgotten, so the next call retries.
import { API_BASE_URL } from "./config";

export const CONTENT_API_BASE = `${API_BASE_URL}/v1`;

// Error from the content API. `type` is the API's stable problem slug
// (`verse-not-found`, `content-unavailable`, `rate-limited` ...) or
// `network-error` when no response arrived, or `http-error` for a non-2xx
// response that is not a problem document.
export class ContentApiError extends Error {
  constructor({
    status = 0,
    type = "http-error",
    title = "",
    detail = "",
    retryAfter = null,
    errors = null,
    reference = null,
  } = {}) {
    super(detail || title || type);
    this.name = "ContentApiError";
    this.status = status;
    this.type = type;
    this.title = title;
    this.detail = detail;
    this.retryAfter = retryAfter;
    this.errors = errors;
    this.reference = reference;
  }
}

export const isAbortError = (error) =>
  error?.name === "AbortError" || error?.type === "aborted";

// Builds `${CONTENT_API_BASE}${path}?...`. Keys are sorted, array values are
// written as repeated keys and sorted, and empty values are left out, so equal
// queries always produce the same URL (and share one HTTP cache entry).
export function buildContentUrl(path, params = {}) {
  const query = new URLSearchParams();
  for (const key of Object.keys(params).sort()) {
    const value = params[key];
    if (value === undefined || value === null || value === "") continue;
    if (Array.isArray(value)) {
      [...new Set(value.map(String))]
        .filter((v) => v !== "")
        .sort()
        .forEach((v) => query.append(key, v));
    } else {
      query.append(key, String(value));
    }
  }
  const search = query.toString();
  return `${CONTENT_API_BASE}${path}${search ? `?${search}` : ""}`;
}

const parseRetryAfter = (header) => {
  if (!header) return null;
  const seconds = Number(header);
  if (Number.isFinite(seconds)) return Math.max(0, seconds);
  const date = Date.parse(header);
  return Number.isNaN(date) ? null : Math.max(0, Math.ceil((date - Date.now()) / 1000));
};

async function errorFromResponse(response) {
  const retryAfter = parseRetryAfter(response.headers.get("Retry-After"));
  const contentType = response.headers.get("Content-Type") || "";
  let problem = null;
  if (contentType.includes("json")) {
    try {
      problem = await response.json();
    } catch {
      problem = null;
    }
  }
  return new ContentApiError({
    status: response.status,
    type: problem?.type || "http-error",
    title: problem?.title || response.statusText || "",
    detail: problem?.detail || "",
    retryAfter,
    errors: problem?.errors || null,
    reference: problem?.reference || null,
  });
}

// One request helper for every content call.
export async function request(path, { params, signal } = {}) {
  const url = buildContentUrl(path, params);
  let response;
  try {
    response = await fetch(url, {
      method: "GET",
      headers: { Accept: "application/json" },
      signal,
    });
  } catch (error) {
    if (isAbortError(error)) throw error;
    throw new ContentApiError({
      type: "network-error",
      title: "Network error",
      detail: "The content server could not be reached.",
    });
  }

  if (!response.ok) {
    throw await errorFromResponse(response);
  }

  try {
    return await response.json();
  } catch {
    throw new ContentApiError({
      status: response.status,
      type: "invalid-response",
      title: "Invalid response",
      detail: "The content server sent a response that could not be read.",
    });
  }
}

const memo = new Map();

function memoised(key, load) {
  if (memo.has(key)) return memo.get(key);
  const promise = load().catch((error) => {
    memo.delete(key);
    throw error;
  });
  memo.set(key, promise);
  return promise;
}

// For tests: forget every memoised response.
export function clearContentApiMemo() {
  memo.clear();
}

export const contentApi = {
  // `{ contentVersion, areas, attribution }`
  getContentVersion({ signal } = {}) {
    return request("/content/version", { signal });
  },

  // `{ contentVersion, books: [...] }`, memoised.
  getBooks() {
    return memoised("books", () => request("/books"));
  },

  // `{ contentVersion, verse }`. `ref`: 8 digits (`40001001`) or dotted
  // (`Matt.1.1`, `1Corinthians.1.1`).
  getVerse(ref, { include = "words", signal } = {}) {
    const params = include === "words" ? {} : { include };
    return request(`/verses/${encodeURIComponent(String(ref).trim())}`, {
      params,
      signal,
    });
  },

  // `{ contentVersion, excludeIgnored, verse }`. Never memoised (no-store).
  getRandomVerse({ books, exclude, include = "words", signal } = {}) {
    const params = {
      book: books && books.length ? books : undefined,
      exclude: exclude && exclude.length ? exclude.slice(-100) : undefined,
      include: include === "words" ? undefined : include,
    };
    return request("/verses/random", { params, signal });
  },

  // `{ contentVersion, wordList, items }`, memoised per list.
  getWordList(id) {
    return memoised(`word-list:${id}`, () =>
      request(`/grammar/word-lists/${encodeURIComponent(id)}`),
    );
  },
};
