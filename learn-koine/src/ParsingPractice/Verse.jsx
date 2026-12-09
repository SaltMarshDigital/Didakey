import { useState, useEffect, useMemo, useCallback, useRef } from "react";
import "./Verse.css";
import CheckWord from "./CheckWord.jsx";
import Word from "./Word.jsx";
import { useSelector, useDispatch } from "react-redux";
import {
  selectVerseSlice,
  selectVerseReference,
  setMode,
  selectVerseMode,
} from "../features/verseSlice";
import { clearWord } from "../features/wordSlice";
import { resetFoundWords, setCurrentScore } from "../features/scoreSlice";
import { getOrSetHighScore, removeHighscore } from "../utils";
import { contentApi } from "../api/contentApi";
import { toLegacyWord } from "./legacyWord";
import { useVerseLoader } from "./useVerseLoader";
import VerseStatus from "./VerseStatus.jsx";
// import { setArticleCount } from "../features/countSlice";
import { ArticleGrid } from "./ArticleGrid.jsx";
import { PassageNumber } from "./PassageNumber.jsx";
import Menu from "../Menu";
import "../Menu.css";
import ConjuctionGrid from "./ConjuctionGrid.jsx";
import PrepositionGrid from "./PrepositionGrid.jsx";
import PronounGrid from "./PronounGrid.jsx";
import VerbGrid from "../Verbs/VerbGrid.jsx";
import PickVerse from "./PickVerse.jsx";
// import Toolkit from "./Toolkit.jsx";
import AdverbGrid from "./AdverbGrid.jsx";
import ParticleGrid from "./ParticleGrid.jsx";
import { setVerbType } from "../features/verbSlice";
import HelpTool from "../HelpTool.jsx";
import ScoreBoard from "./ScoreBoard.jsx";
import ToolkitPopup from "./ToolkitPopup.jsx";
import { useAuth } from "../AuthContext.jsx";
import { AUTH_ENABLED } from "../authConfig.js";
import { saveGuestResumeLocation } from "../guestProgress.js";

const BLANK_GRID = {
  vocative: "-clear",
  nominative: "-clear",
  genitive: "-clear",
  dative: "-clear",
  accusative: "-clear",
  singular: "-clear",
  plural: "-clear",
  masculine: "-clear",
  feminine: "-clear",
  neuter: "-clear",
  first: "-clear",
  second: "-clear",
  third: "-clear",
};

const GUEST_DEPONENT_SETTING_KEY = "didakey.guest.enableDeponentVerbs";

const readGuestDeponentSetting = () => {
  try {
    if (AUTH_ENABLED && localStorage.getItem("token")) return false;
    return localStorage.getItem(GUEST_DEPONENT_SETTING_KEY) === "true";
  } catch (error) {
    console.error("Unable to read guest deponent setting:", error);
    return false;
  }
};

// "/parsing-verse/Matthew-1-1" or "/parsing-verse/1-Corinthians-01-01" →
// "Matthew.1.1", "1Corinthians.1.1" (the API accepts the English book name
// without spaces or hyphens). Anything else is sent as typed, so the API's
// `invalid-reference` message explains it.
export const referenceFromPath = (pathname) => {
  let segment = pathname.replace(/^\/parsing-verse\/?/, "");
  try {
    segment = decodeURIComponent(segment);
  } catch {
    // keep it as it is
  }
  segment = segment.replace(/\/+$/, "");
  if (!segment) return null;
  const parts = segment.split("-");
  if (parts.length >= 3) {
    const [chapter, verse] = parts.slice(-2);
    const book = parts.slice(0, -2).join("");
    if (book && /^\d+$/.test(chapter) && /^\d+$/.test(verse)) {
      return `${book}.${Number(chapter)}.${Number(verse)}`;
    }
  }
  return segment;
};

const pad2 = (n) => (n < 10 ? "0" + n : String(n));

// The address bar form Parsing Practice has always written:
// "/parsing-verse/1-Corinthians-01-01".
export const pathForVerse = (verse) =>
  `/parsing-verse/${verse.book.name.split(" ").join("-")}-${pad2(verse.chapter)}-${pad2(verse.verseNumber)}`;

const Verse = () => {
  let [word] = useState("");
  const dispatch = useDispatch();
  const [reset, setReset] = useState(true);
  const { user, loading: authLoading } = useAuth();
  const [enableDeponentVerbs, setEnableDeponentVerbs] = useState(readGuestDeponentSetting);

  const [bookListIsOpen, setBookListIsOpen] = useState(false);
  const [chapterListIsOpen, setChapterListIsOpen] = useState(false);
  const [verseListIsOpen, setVerseListIsOpen] = useState(false);

  const [chosenBook, setChosenBook] = useState("");
  const [chosenChapter, setChosenChapter] = useState("");
  const [chosenVerse, setChosenVerse] = useState("");

  //this is for VerbGrid. Must be set to false to stop random verb after correct guesses.
  const [correctCount, setCorrectCount] = useState(false);

  // Popup state management
  const [showPopup, setShowPopup] = useState(false);
  const [popupPosition, setPopupPosition] = useState({ x: 0, y: 0 });
  const [popupCallback, setPopupCallback] = useState(null);

  // Word parsing state for the current session
  const [wordParsingState, setWordParsingState] = useState({});

  const [articleGrid, setArticleGrid] = useState(BLANK_GRID);

  // Get verse data from Redux - must be before useEffect that uses verseReference
  const verse = useSelector(selectVerseSlice);
  const verseMode = useSelector(selectVerseMode);
  const verseReference = useSelector(selectVerseReference);

  useEffect(() => {
    if (authLoading || user) return;

    try {
      localStorage.setItem(GUEST_DEPONENT_SETTING_KEY, String(enableDeponentVerbs));
    } catch (error) {
      console.error("Unable to save guest deponent setting:", error);
    }
  }, [enableDeponentVerbs, authLoading, user]);

  const { status, loadVerse, loadRandom, retry } = useVerseLoader();
  const [books, setBooks] = useState(null);

  // Books for the verse menus (memoised by contentApi for the page). If they
  // could not be loaded, try again once a verse loads.
  const haveBooks = books !== null;
  useEffect(() => {
    if (haveBooks || status.state === "loading") return undefined;
    let active = true;
    contentApi.getBooks().then(
      (body) => active && setBooks(body.books),
      (error) => console.error("Unable to load books:", error),
    );
    return () => {
      active = false;
    };
  }, [haveBooks, status.state]);

  // First verse: the one in the address bar, else a random one.
  useEffect(() => {
    const currentPath = window.location.pathname;
    const resumePath = currentPath === "/parsing-verse" ? "/parsing-verse/" : currentPath;
    saveGuestResumeLocation(resumePath);
    const reference = referenceFromPath(currentPath);
    if (reference) {
      loadVerse(reference, "url");
    } else {
      if (currentPath === "/parsing-verse") {
        window.history.replaceState(
          { set: "setting url" },
          "",
          "/parsing-verse/"
        );
      }
      loadRandom();
    }
    dispatch(setMode("definite article"));
    dispatch(setVerbType(""));
  }, [dispatch, loadVerse, loadRandom]);

  // Verses picked with the menus, prev, next and the random buttons go in the
  // address bar, so a reload or "continue where you left off" returns to them.
  const showInAddressBar = (loaded) => {
    if (loaded) {
      window.history.replaceState({ new: "new" }, "", pathForVerse(loaded));
      saveGuestResumeLocation(window.location.pathname);
    }
  };

  const goToVerse = useCallback(
    async (reference) => showInAddressBar(await loadVerse(reference)),
    [loadVerse],
  );

  const goToRandomVerse = useCallback(
    async () => showInAddressBar(await loadRandom()),
    [loadRandom],
  );

  // A new verse starts clean: no word, grid, score or menu choice carried
  // over, and the verse left behind keeps no saved score of 0.
  const previousReference = useRef("");
  useEffect(() => {
    setWordParsingState({});
    setArticleGrid(BLANK_GRID);
    setChosenBook("");
    setChosenChapter("");
    setChosenVerse("");
    dispatch(clearWord());
    dispatch(setCurrentScore(0));
    dispatch(resetFoundWords());

    const left = previousReference.current;
    previousReference.current = verseReference;
    if (left && left !== verseReference) {
      getOrSetHighScore(left).then((score) => {
        if (score === 0) {
          removeHighscore(left);
        }
      });
    }
  }, [verseReference, dispatch]);

  const blankGrid = BLANK_GRID;

  let practiceGrid;
  switch (verseMode) {
    case "Conjunction":
      practiceGrid = (
        <ConjuctionGrid reset={reset} verseReference={verseReference} wordParsingState={wordParsingState} setWordParsingState={setWordParsingState} />
      );
      break;
    case "Preposition":
      practiceGrid = (
        <PrepositionGrid reset={reset} verseReference={verseReference} wordParsingState={wordParsingState} setWordParsingState={setWordParsingState} />
      );
      break;
    case "Pronoun":
      practiceGrid = (
        <PronounGrid reset={reset} verseReference={verseReference} wordParsingState={wordParsingState} setWordParsingState={setWordParsingState} />
      );
      break;
    case "Verb":
      practiceGrid = (
        <VerbGrid
          verbMode={"parsing"}
          correctCount={correctCount}
          setCorrectCount={setCorrectCount}
          reset={reset}
          dispatch={dispatch}
          verseReference={verseReference}
          wordParsingState={wordParsingState}
          setWordParsingState={setWordParsingState}
          enableDeponentVerbs={enableDeponentVerbs}
        />
      );
      break;
    case "Adverb":
      practiceGrid = (
        <AdverbGrid reset={reset} verseReference={verseReference} wordParsingState={wordParsingState} setWordParsingState={setWordParsingState} />
      );
      break;
    case "Particle":
      practiceGrid = (
        <ParticleGrid rese={reset} verseReference={verseReference} wordParsingState={wordParsingState} setWordParsingState={setWordParsingState} />
      );
      break;
    default:
      practiceGrid = (
        <ArticleGrid
          articleGrid={articleGrid}
          setArticleGrid={setArticleGrid}
          verseReference={verseReference}
          wordParsingState={wordParsingState}
          setWordParsingState={setWordParsingState}
        />
      );
  }

  const verseWords = useMemo(
    () => (verse?.words ?? []).map(toLegacyWord),
    [verse],
  );

  // useMemo(
  //   () => filterTodos(todos, tab),
  //   [todos, tab]
  // );

  //close drop down menues on off-click
  useEffect(() => {
    const offClickCloseMenu = (e) => {
      if (
        !["booklist-button", "chapterlist-button", "verselist-button"].includes(
          e.target.className
        ) &&
        !e.target.className.includes("list-option") &&
        !e.target.className.includes("toolkit-popup") &&
        !e.target.className.includes("popup-tool")
      ) {
        setBookListIsOpen(false);
        setChapterListIsOpen(false);
        setVerseListIsOpen(false);
        setShowPopup(false);
      }
    };

    document.addEventListener("click", offClickCloseMenu);

    return () => {
      document.removeEventListener("click", offClickCloseMenu);
    };
  }, []);

  return (
    <>
      <div className="verse-component">
        <div>
          <Menu
            enableDeponentVerbs={enableDeponentVerbs}
            setEnableDeponentVerbs={setEnableDeponentVerbs}
          />
        </div>
        <ScoreBoard />
        <br></br>
        <PickVerse
          books={books}
          verse={verse}
          onGo={goToVerse}
          onPrev={goToVerse}
          onNext={goToVerse}
          bookListIsOpen={bookListIsOpen}
          chapterListIsOpen={chapterListIsOpen}
          verseListIsOpen={verseListIsOpen}
          setBookListIsOpen={setBookListIsOpen}
          setChapterListIsOpen={setChapterListIsOpen}
          setVerseListIsOpen={setVerseListIsOpen}
          chosenBook={chosenBook}
          setChosenBook={setChosenBook}
          chosenChapter={chosenChapter}
          setChosenChapter={setChosenChapter}
          chosenVerse={chosenVerse}
          setChosenVerse={setChosenVerse}
        />
        <div className="verse-sentence">
          {status.state === "ready" && verseWords.map((word, i) => {
            return (
              <Word
                key={verseReference + "-" + (word.position ?? i)}
                word={word}
                wordIndex={i}
                setArticleGrid={setArticleGrid}
                setReset={setReset}
                reset={reset}
                blankGrid={blankGrid}
                verseReference={verseReference}
                setShowPopup={setShowPopup}
                setPopupPosition={setPopupPosition}
                setPopupCallback={setPopupCallback}
                wordParsingState={wordParsingState}
                setWordParsingState={setWordParsingState}
              />
            );
          })}
          <VerseStatus status={status} onRetry={retry} onRandom={goToRandomVerse} />
          <br></br>
          <br></br>
          {status.state === "ready" && <PassageNumber />}
          <br></br>
          <div>
            <CheckWord word={word} onRandomVerse={goToRandomVerse}>
              {practiceGrid}
            </CheckWord>
          </div>

          {
            /*<Toolkit />*/
          }
        </div>
        <HelpTool pageName={"parse-help"} />
      </div>
      {showPopup && popupCallback && (
        <ToolkitPopup
          position={popupPosition}
          onSelectMode={popupCallback}
        />
      )}
    </>
  );
};

export default Verse;
