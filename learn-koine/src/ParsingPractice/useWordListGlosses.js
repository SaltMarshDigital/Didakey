import { useCallback, useEffect, useState } from "react";
import { contentApi } from "../api/contentApi";

// `{ [itemId]: gloss }` for a grammar word list (`prepositions`,
// `conjunctions`), the shape the quiz's `randomChoicesSelection` draws
// distractors from. The list is fetched once per page (contentApi memoises it).
export function glossesFromWordList(body) {
  const glosses = {};
  for (const item of body?.items ?? []) {
    if (item.gloss) glosses[item.id] = item.gloss;
  }
  return glosses;
}

export function useWordListGlosses(id, enabled = true) {
  const [state, setState] = useState({ glosses: null, error: null });
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    if (!enabled) return undefined;
    let active = true;
    contentApi.getWordList(id).then(
      (body) => active && setState({ glosses: glossesFromWordList(body), error: null }),
      (error) => active && setState({ glosses: null, error }),
    );
    return () => {
      active = false;
    };
  }, [id, enabled, attempt]);

  const retry = useCallback(() => {
    setState({ glosses: null, error: null });
    setAttempt((n) => n + 1);
  }, []);

  return { ...state, retry };
}
