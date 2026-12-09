// Base URL of the backend API, without a trailing slash.
// Set VITE_API_BASE_URL to override. In production the API is expected to be
// served from the same origin as the site, under /api.
const fallback = import.meta.env.DEV ? "http://localhost:5092/api" : "/api";

export const API_BASE_URL = (
  import.meta.env.VITE_API_BASE_URL || fallback
).replace(/\/+$/, "");
