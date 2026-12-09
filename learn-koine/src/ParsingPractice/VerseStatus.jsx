import { useEffect, useState } from "react";
import "./Verse.css";

// Problem types that mean "this reference is not a verse we can show".
export const NOT_A_VERSE = new Set([
  "verse-not-found",
  "verse-omitted",
  "chapter-not-found",
  "book-not-found",
  "invalid-reference",
  "no-matching-verse",
]);

// What to tell the learner for a failed verse load, and which buttons to offer.
export function describeVerseError(error) {
  const type = error?.type;
  if (NOT_A_VERSE.has(type)) {
    return {
      message: error.detail || "That verse could not be found.",
      retry: false,
      random: true,
    };
  }
  if (type === "content-unavailable") {
    return {
      message:
        "The Greek text is not available yet. Please try again in a little while.",
      retry: true,
      random: false,
    };
  }
  if (type === "rate-limited") {
    return {
      message: "Too many requests for a moment.",
      retry: true,
      random: false,
      waitSeconds: Math.max(1, Math.ceil(error.retryAfter ?? 5)),
    };
  }
  return {
    message: "Couldn't load this verse.",
    retry: true,
    random: false,
  };
}

const RetryButton = ({ waitSeconds, onRetry }) => {
  const [remaining, setRemaining] = useState(waitSeconds ?? 0);

  useEffect(() => {
    if (remaining <= 0) return undefined;
    const timer = setTimeout(() => setRemaining((n) => n - 1), 1000);
    return () => clearTimeout(timer);
  }, [remaining]);

  return (
    <button className="button" onClick={onRetry} disabled={remaining > 0}>
      {remaining > 0 ? `Retry in ${remaining}s` : "Retry"}
    </button>
  );
};

const VerseStatus = ({ status, onRetry, onRandom }) => {
  if (status.state === "loading" || status.state === "idle") {
    return (
      <p className="verse-status" role="status">
        Loading verse…
      </p>
    );
  }

  if (status.state !== "error") return null;

  const { message, retry, random, waitSeconds } = describeVerseError(status.error);
  return (
    <div className="verse-status verse-status-error" role="alert">
      <p>{message}</p>
      <div className="verse-status-actions">
        {retry && (
          <RetryButton
            key={`${status.error?.type}-${waitSeconds ?? 0}`}
            waitSeconds={waitSeconds}
            onRetry={onRetry}
          />
        )}
        {random && (
          <button className="button" onClick={() => onRandom()}>
            Random verse
          </button>
        )}
      </div>
    </div>
  );
};

export default VerseStatus;
