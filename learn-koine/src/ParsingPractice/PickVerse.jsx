import "./PickVerse.css";

const pad2 = (n) => (Number(n) < 10 ? "0" + Number(n) : String(n));

// 8-digit verse reference (the VerseScores format): book, chapter, verse.
export const toReference = (bookId, chapter, verse) =>
  `${bookId}${String(chapter).padStart(3, "0")}${String(verse).padStart(3, "0")}`;

// Chapter numbers of a book from the content API's `books` list.
export const chaptersOf = (book) =>
  book ? book.chapterLastVerses.map((_, i) => i + 1) : [];

// Verse numbers a chapter offers: 1 to its last verse, without the verses this
// edition omits (Matthew 17:21 ...).
export const versesOf = (book, chapter) => {
  const last = book?.chapterLastVerses?.[Number(chapter) - 1];
  if (!last) return [];
  const missing = book.missingVerses?.[String(Number(chapter))] ?? [];
  const verses = [];
  for (let i = 1; i <= last; i++) {
    if (!missing.includes(i)) verses.push(i);
  }
  return verses;
};

const PickVerse = ({
  books,
  verse,
  onGo,
  onPrev,
  onNext,
  setVerseListIsOpen,
  setChapterListIsOpen,
  setBookListIsOpen,
  bookListIsOpen,
  chapterListIsOpen,
  verseListIsOpen,
  chosenBook,
  setChosenBook,
  chosenChapter,
  setChosenChapter,
  chosenVerse,
  setChosenVerse,
}) => {
  const bookList = books ?? [];

  const currentBookName = chosenBook || verse?.book?.name || "";
  const currentBook = bookList.find((b) => b.name === currentBookName);
  const currentChapter = chosenChapter || (verse ? pad2(verse.chapter) : "");
  const currentVerse = chosenVerse || (verse ? pad2(verse.verseNumber) : "");

  const chapterList = chaptersOf(currentBook);
  const verseList = versesOf(currentBook, currentChapter);

  const makeHighlight = (e) => {
    e.preventDefault();
    const specificList = e.target.className.split(" ")[1];

    const options = ["book-option", "chapter-option", "verse-option"];
    const classesToRemove = options.slice(options.indexOf(specificList));

    classesToRemove.forEach((className) => {
      removeHighlight(className);
    });

    e.target.classList.add("selected");
  };

  const removeHighlight = (listOption) => {
    const highlightedChoices = document.getElementsByClassName(listOption);
    for (let i = 0; i < highlightedChoices.length; i++) {
      highlightedChoices[i].className = `list-option ${listOption}`;
    }
    return;
  };

  const handlePickBook = (e) => {
    e.preventDefault();
    makeHighlight(e);
    setChosenBook(e.target.dataset.book);
    setChosenVerse("Select Verse");
    setChosenChapter("Select Chapter");
  };

  const handlePickChapter = (e) => {
    e.preventDefault();
    makeHighlight(e);
    setChosenBook(currentBookName);
    setChosenVerse("Select Verse");
    setChosenChapter(pad2(e.target.innerHTML));
  };

  const handlePickVerse = (e) => {
    e.preventDefault();
    makeHighlight(e);
    setChosenBook(currentBookName);
    setChosenChapter(currentChapter);
    setChosenVerse(pad2(e.target.innerHTML));
  };

  const closeLists = () => {
    setBookListIsOpen(false);
    setChapterListIsOpen(false);
    setVerseListIsOpen(false);
  };

  const goToChosenVerse = () => {
    closeLists();
    const chapter = Number(currentChapter);
    const verseNumber = Number(currentVerse);
    if (
      !currentBook ||
      !Number.isInteger(chapter) ||
      !Number.isInteger(verseNumber) ||
      !versesOf(currentBook, chapter).includes(verseNumber)
    ) {
      return alert("Check verse reference");
    }
    onGo(toReference(currentBook.id, chapter, verseNumber));
  };

  const handlePrev = () => {
    closeLists();
    if (!verse) return;
    if (!verse.previousRef) return alert("You are already at the beginning.");
    onPrev(verse.previousRef);
  };

  const handleNext = () => {
    closeLists();
    if (!verse) return;
    if (!verse.nextRef) return alert("You've reached the end!");
    onNext(verse.nextRef);
  };

  return (
    <div className="pick-component">
      <div className="nav-buttons">
        <button className="button" onClick={handlePrev}>
          prev
        </button>
        <button className="button" onClick={handleNext}>
          next
        </button>
      </div>
      <div className="pick-verse-grid">
        <div style={{ color: "red" }} className="drop-lists">
          <button
            onClick={() => setBookListIsOpen(!bookListIsOpen)}
            className="booklist-button"
          >
            {currentBookName}
          </button>
        </div>
        <div className="drop-lists">
          <button
            onClick={() => setChapterListIsOpen(!chapterListIsOpen)}
            className="chapterlist-button"
          >
            {currentChapter}
          </button>
        </div>
        <div className="drop-lists">
          <button
            onClick={() => setVerseListIsOpen(!verseListIsOpen)}
            className="verselist-button"
          >
            {currentVerse}
          </button>
        </div>
        <button className="go-button" onClick={goToChosenVerse}>
          Go
        </button>
        <div className={`lists ${bookListIsOpen}`} id="book-list">
          {bookList.map((book) => {
            return (
              <div
                className="list-option book-option"
                data-book={book.name}
                onClick={handlePickBook}
                key={book.id}
              >
                {book.name}
              </div>
            );
          })}
        </div>
        <div className={`lists ${chapterListIsOpen}`} id="chapter-list">
          {chapterList.map((chapter) => {
            return (
              <div
                className="list-option chapter-option"
                onClick={handlePickChapter}
                key={chapter}
              >
                {chapter}
              </div>
            );
          })}
        </div>
        <div className={`lists ${verseListIsOpen}`} id="verse-list">
          {verseList.map((verseNumber) => {
            return (
              <div
                className="list-option verse-option"
                onClick={handlePickVerse}
                key={verseNumber}
              >
                {verseNumber}
              </div>
            );
          })}
        </div>
      </div>
    </div>
  );
};

export default PickVerse;
