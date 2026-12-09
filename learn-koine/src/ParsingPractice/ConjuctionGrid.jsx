import "./Word.css";
import { randomChoicesSelection } from "../quizChoices";
import { selectWordSlice, selectCurrentWordIndex } from "../features/wordSlice";
import { useSelector, useDispatch } from "react-redux";
import { useEffect, useMemo, useState } from "react";
import { useWordListGlosses } from "./useWordListGlosses";
import { isConjunctionWord, isQuizChoiceCorrect } from "./gradeAnswers";
import {
  selectScoreSlice,
  setCorrectWorth,
  setWrongWorth,
  setCurrentScore,
  increaseCorrect,
  increaseWrong,
} from "../features/scoreSlice";

import { scoringFunction } from "../utils";

const ConjuctionGrid = ({ reset, verseReference, wordParsingState, setWordParsingState }) => {
  const word = useSelector(selectWordSlice);
  const currentWordIndex = useSelector(selectCurrentWordIndex);
  const dispatch = useDispatch();
  const scoreObject = useSelector(selectScoreSlice);
  const [gridState, setGridState] = useState({});

  const isQuizWord = isConjunctionWord(word.parse);
  // Distractors come from the whole conjunctions list, fetched once per page; the
  // right answer is the word's own `quizGloss` from the verse.
  const { glosses, error: listError, retry: retryList } = useWordListGlosses(
    "conjunctions",
  );

  const guessArray = useMemo(() => {
    if (!isQuizWord || !glosses || !word.quizGloss) return null;
    return randomChoicesSelection(glosses, word.quizGloss) ?? null;
  }, [word, isQuizWord, glosses]);

  useEffect(() => {
    dispatch(setCorrectWorth(25));
    dispatch(setWrongWorth(5));
    
    // Restore grid state from wordParsingState
    if (currentWordIndex !== null && wordParsingState[currentWordIndex]?.gridSelections) {
      setGridState(wordParsingState[currentWordIndex].gridSelections);
    } else {
      setGridState({});
    }
  }, [word, reset, dispatch, currentWordIndex, wordParsingState]);

  const checkCase = async (e) => {
    let choice = e.target.textContent;
    if (scoreObject.correctFound >= 1) {
      return;
    }
    
    if (e.target.className.includes("correct") || e.target.className.includes("wrong")) {
      return;
    }
    
    let newClass = "";
    
    if (isQuizChoiceCorrect(choice, word.quizGloss)) {
      newClass = " correct";
      e.target.className = e.target.className + newClass;
      dispatch(increaseCorrect());
      const newScore = await scoringFunction(scoreObject, "correct", verseReference);
      dispatch(setCurrentScore(newScore));
    } else {
      dispatch(increaseWrong());
      const newScore = await scoringFunction(scoreObject, "wrong");
      dispatch(setCurrentScore(newScore));
      newClass = " wrong";
      e.target.className = e.target.className + newClass;
    }
    
    // Save grid state
    const newGridState = { ...gridState, [choice]: newClass };
    setGridState(newGridState);
    
    if (currentWordIndex !== null) {
      setWordParsingState(prev => ({
        ...prev,
        [currentWordIndex]: {
          ...prev[currentWordIndex],
          gridSelections: newGridState
        }
      }));
    }
  };

  return (
    <div className="categories">
      <div className="cases-grid">
        {isQuizWord && !guessArray ? (
          listError ? (
            <>
              <div className={"case-option"}>Couldn't load the choices.</div>
              <div className={"case-option"} onClick={retryList}>
                Retry
              </div>
            </>
          ) : (
            <div className={"case-option"}>Loading choices…</div>
          )
        ) : isQuizWord ? (
          guessArray.map((guess) => {
            return (
              <div
                className={"case-option" + (gridState[guess] || "")}
                onClick={(e) => checkCase(e)}
                key={guess}
              >
                {guess}
              </div>
            );
          })
        ) : (
          <>
            <div className={"case-option"}>Pick</div>
            <div className={"case-option"}>A</div>
            <div className={"case-option"}>Conjunction</div>
            <div className={"case-option"}>☺</div>
          </>
        )}
      </div>
    </div>
  );
};

export default ConjuctionGrid;
