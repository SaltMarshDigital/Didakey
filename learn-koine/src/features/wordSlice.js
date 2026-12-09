import { createSlice } from "@reduxjs/toolkit";
import { partOfSpeechFromParse } from "../ParsingPractice/legacyWord";

const wordSlice = createSlice({
  name: "word",
  initialState: {
    word: null,
    partOfSpeech: null,
    parse: "",
    gNum: "",
    gloss: "",
    quizGloss: null,
    acceptedParsing: null,
    currentWordIndex: null,
  },
  reducers: {
    // Payload: a word from `toLegacyWord` (Parsing Practice) or from the
    // bundled lexicon (Verb Practice: `{ word, parse }`). The part of speech
    // comes from the payload, or else from its parse string; nothing is looked
    // up in bundled content.
    setWord: (state, action) => {
      const { word, parse, gNum, gloss, partOfSpeech, quizGloss, acceptedParsing } =
        action.payload;
      state.word = word;
      state.parse = parse ?? "";
      state.gNum = gNum;
      state.gloss = gloss;
      state.partOfSpeech = partOfSpeech || partOfSpeechFromParse(parse);
      state.quizGloss = quizGloss ?? null;
      state.acceptedParsing = acceptedParsing ?? null;
    },
    checkWordSlice: (state) => {
      console.log(state.word.word);
    },
    clearWord: (state) => {
      state.word = null;
      state.partOfSpeech = null;
      state.parse = "";
      state.gNum = "";
      state.gloss = "";
      state.quizGloss = null;
      state.acceptedParsing = null;
      state.currentWordIndex = null;
    },
    setCurrentWordIndex: (state, action) => {
      state.currentWordIndex = action.payload;
    },
  },
});

export const { checkWordSlice, clearWord, setWord, setCurrentWordIndex } =
  wordSlice.actions;

export const selectWordSlice = (state) => state.word; //returns an object {word: της, partOfSpeech: "article", gloss: "the"}
export const selectCurrentWordIndex = (state) => state.word.currentWordIndex;

export default wordSlice.reducer;
