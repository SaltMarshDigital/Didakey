import { useCallback, useEffect, useRef, useState } from "react";
import { useDispatch } from "react-redux";
import { contentApi, isAbortError } from "../api/contentApi";
import { setVerse } from "../features/verseSlice";

const RECENT_LIMIT = 50;

// The prefetched next verse, if it is the one asked for; if it failed, ask again.
function takeNext(prefetchRef, ref, signal) {
  const prefetched = prefetchRef.current.next;
  prefetchRef.current.next = null;
  if (prefetched && prefetched.ref === ref) {
    return prefetched.promise.catch(() => contentApi.getVerse(ref, { signal }));
  }
  return contentApi.getVerse(ref, { signal });
}

function takeRandom(prefetchRef, recentRefs, signal) {
  const prefetched = prefetchRef.current.random;
  prefetchRef.current.random = null;
  const fresh = () =>
    contentApi.getRandomVerse({ exclude: recentRefs.current, signal });
  return prefetched ? prefetched.catch(fresh) : fresh();
}

// Loads Parsing Practice verses from the content API into Redux, with one
// request in flight at a time (a new load aborts the previous one), a status
// for the loading and error states, and a prefetch of what "next" or "random
// verse" will most likely ask for (docs/design/content-api.md, section 12).
export function useVerseLoader() {
  const dispatch = useDispatch();
  const [status, setStatus] = useState({ state: "idle", error: null });
  const controllerRef = useRef(null);
  const retryRef = useRef(null);
  const recentRefs = useRef([]);
  const lastKind = useRef(null);
  const prefetchRef = useRef({ next: null, random: null });
  const [loaded, setLoaded] = useState(null);

  useEffect(() => () => controllerRef.current?.abort(), []);

  const remember = (ref) => {
    recentRefs.current = [
      ...recentRefs.current.filter((r) => r !== ref),
      ref,
    ].slice(-RECENT_LIMIT);
  };

  const run = useCallback(
    async (kind, fetcher, retry) => {
      controllerRef.current?.abort();
      const controller = new AbortController();
      controllerRef.current = controller;
      retryRef.current = retry;
      setStatus({ state: "loading", error: null });
      try {
        const body = await fetcher(controller.signal);
        if (controller.signal.aborted) return null;
        if (body.excludeIgnored) recentRefs.current = [];
        remember(body.verse.ref);
        lastKind.current = kind;
        dispatch(setVerse(body.verse));
        setLoaded({ verse: body.verse, kind });
        setStatus({ state: "ready", error: null });
        return body.verse;
      } catch (error) {
        if (controller.signal.aborted || isAbortError(error)) return null;
        setStatus({ state: "error", error });
        return null;
      }
    },
    [dispatch],
  );

  const loadVerse = useCallback(
    function load(ref, kind = "reference") {
      return run(kind, (signal) => takeNext(prefetchRef, ref, signal), () => load(ref, kind));
    },
    [run],
  );

  const loadRandom = useCallback(
    function load() {
      return run("random", (signal) => takeRandom(prefetchRef, recentRefs, signal), load);
    },
    [run],
  );

  const retry = useCallback(() => retryRef.current?.(), []);

  // After a verse is shown, start the request the learner is most likely to
  // make next: another random verse after a random one, else the next verse
  // (which the HTTP cache keeps even if it is never used).
  useEffect(() => {
    if (!loaded) return;
    if (loaded.kind === "random") {
      const promise = contentApi.getRandomVerse({ exclude: recentRefs.current });
      promise.catch(() => {});
      prefetchRef.current.random = promise;
    } else if (loaded.verse.nextRef) {
      const ref = loaded.verse.nextRef;
      const promise = contentApi.getVerse(ref);
      promise.catch(() => {});
      prefetchRef.current.next = { ref, promise };
    }
  }, [loaded]);

  return { status, loadVerse, loadRandom, retry, loaded };
}
