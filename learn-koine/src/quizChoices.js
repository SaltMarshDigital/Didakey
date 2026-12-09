// Picks the four answers shown in the preposition and conjunction quizzes:
// the right gloss plus three distractors from `obj` (key → gloss) that share
// no "/"-separated part with it or with each other, in random order.
// Moved out of greek_text/parseLexicon.js so the quiz grids do not load the
// bundled lexicon; parseLexicon.js re-exports it.
export const randomChoicesSelection = (obj, conjunctionGloss) => {
  try {
    let initialArray = [conjunctionGloss];
    let initialGlossArray = conjunctionGloss.split("/");
    while (initialArray.length < 4) {
      const keys = Object.keys(obj);
      let randomGloss = obj[keys[Math.floor(Math.random() * keys.length)]];

      let glossArray = randomGloss.split("/");
      if (
        !glossArray.some((e) => initialArray.includes(e)) &&
        !initialGlossArray.some((e) => glossArray.includes(e)) &&
        !initialArray.includes(randomGloss)
      ) {
        initialArray.push(randomGloss);
      }
    }

    //randomize the array
    let randomArray = initialArray.slice();
    for (let i = randomArray.length - 1; i > 0; i--) {
      const j = Math.floor(Math.random() * (i + 1));
      [randomArray[i], randomArray[j]] = [randomArray[j], randomArray[i]];
    }
    return randomArray;
  } catch {
    return undefined;
  }
};
