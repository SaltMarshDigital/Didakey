import "./Word.css";
import { selectWordSlice } from "../features/wordSlice";
import { useSelector } from "react-redux";
import { isParticleWord } from "./gradeAnswers";

const ParticleGrid = () => {
  const word = useSelector(selectWordSlice);

  return (
    <div>
      {isParticleWord(word.parse) ? "Correct!" : "Pick a Particle"}
    </div>
  );
};

export default ParticleGrid;
