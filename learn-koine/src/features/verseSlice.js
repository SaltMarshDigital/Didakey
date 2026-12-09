import { createSlice } from "@reduxjs/toolkit";

// The verse shown in Parsing Practice: the `verse` object from the content API
// (`GET /api/v1/verses/{ref}`), or null before the first one loads.
const verseSlice = createSlice({
  name: "verse",
  initialState: {
    verse: null,
    reference: "",
    mode: "definite articles",
  },
  reducers: {
    setVerse: (state, action) => {
      state.verse = action.payload;
      state.reference = action.payload?.ref ?? "";
    },
    clearVerse: (state) => {
      state.verse = null;
      state.reference = "";
    },
    setMode: (state, action) => {
      state.mode = action.payload;
    },
  },
});

export const { clearVerse, setMode, setVerse } = verseSlice.actions;

export const selectVerseSlice = (state) => state.verse.verse;

export const selectVerseReference = (state) => state.verse.reference;

export const selectVerseMode = (state) => state.verse.mode;

export default verseSlice.reducer;
