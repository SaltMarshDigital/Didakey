import "./Word.css";
import { selectWordSlice } from "../features/wordSlice";
import { useSelector } from "react-redux";
import { isAdverbWord } from "./gradeAnswers";

const AdverbGrid = () => {
  const word = useSelector(selectWordSlice);

  return (
    <div>{isAdverbWord(word.parse) ? "Correct!" : "Pick an Adverb"}</div>
  );
};

export default AdverbGrid;
