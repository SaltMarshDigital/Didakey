import { useSelector } from "react-redux";
import { selectVerseMode } from "../features/verseSlice";
import { selectWordSlice } from "../features/wordSlice";
import "./Word.css";

const CheckWord = ({ children, onRandomVerse }) => {
  const { word, partOfSpeech, gloss } = useSelector(selectWordSlice);
  const verseMode = useSelector(selectVerseMode);

  let selectedWord = "";
  let describeWord = ` - ${partOfSpeech}`;

  if (word) {
    selectedWord = word;
  } else {
    selectedWord = " ";
  }

  if (!word) {
    describeWord = `Select ${verseMode}s`;
  } else if (
    partOfSpeech.includes("Noun") ||
    partOfSpeech.includes("Adjective") ||
    partOfSpeech.includes("Verb") ||
    partOfSpeech.includes("Adverb") ||
    partOfSpeech.includes("Particle") ||
    partOfSpeech.includes("Interjection")
  ) {
    describeWord = `${selectedWord} - ${partOfSpeech} - "${gloss}"`;
  } else if (partOfSpeech.includes("Hebrew")) {
    describeWord = `${selectedWord} - Hebrew transliteration (indeclinable) - ${gloss}`;
  } else if (partOfSpeech.includes("Aramaic")) {
    describeWord = `${selectedWord} - Aramaic transliteration (indeclinable) - ${gloss}`;
  } else {
    describeWord = `${selectedWord} - ${partOfSpeech}`;
  }

  return (
    <div>
      <div className="chosen-word">
        <p>{describeWord}</p>
      </div>
      <br></br>
      <div className="grid-area">{children}</div>
      <br></br>
      <div className="button-group">
        <button
          className="button"
          id="Random-Verse-Button"
          onClick={() => onRandomVerse()}
        >
          Random Verse
        </button>
      </div>
    </div>
  );
};

export default CheckWord;
