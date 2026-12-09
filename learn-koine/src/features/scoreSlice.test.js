import reducer, {
  increaseCorrect,
  increaseWrong,
  resetFoundWords,
  setCurrentScore,
} from "./scoreSlice";

describe("scoreSlice", () => {
  it("counts correct and wrong answers and resets them", () => {
    let state = reducer(undefined, increaseCorrect());
    state = reducer(state, increaseCorrect());
    state = reducer(state, increaseWrong());
    state = reducer(state, setCurrentScore(9));
    expect(state).toMatchObject({ correctFound: 2, wrongFound: 1, currentScore: 9 });

    state = reducer(state, resetFoundWords());
    expect(state).toMatchObject({ correctFound: 0, wrongFound: 0, currentScore: 9 });
  });
});
