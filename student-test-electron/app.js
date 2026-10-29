"use strict";

// Demonstration questions. Replace these examples with your own.
const questions = [
  { text: "Which planet is known as the Red Planet?", options: ["Venus", "Mars", "Jupiter"], correctAnswer: 1 },
  { text: "What is the result of 8 × 7?", options: ["54", "56", "64"], correctAnswer: 1 },
  { text: "Which gas do plants absorb from the atmosphere?", options: ["Oxygen", "Nitrogen", "Carbon dioxide"], correctAnswer: 2 },
  { text: "Which is the largest ocean on Earth?", options: ["Atlantic Ocean", "Indian Ocean", "Pacific Ocean"], correctAnswer: 2 },
  { text: "Which of these is a prime number?", options: ["21", "23", "27"], correctAnswer: 1 }
];

let currentQuestion = 0;
let isSubmitted = false;
const selectedAnswers = Array(questions.length).fill(null);

const elements = {
  testView: document.getElementById("test-view"),
  reviewView: document.getElementById("review-view"),
  resultsView: document.getElementById("results-view"),
  questionCount: document.getElementById("question-count"),
  questionNumber: document.getElementById("question-number"),
  questionTitle: document.getElementById("question-title"),
  answerStatus: document.getElementById("answer-status"),
  answerList: document.getElementById("answer-list"),
  questionGrid: document.getElementById("question-grid"),
  previousButton: document.getElementById("previous-button"),
  nextButton: document.getElementById("next-button"),
  progressTrack: document.getElementById("progress-track"),
  progressFill: document.getElementById("progress-fill"),
  answeredCount: document.getElementById("answered-count"),
  completionFill: document.getElementById("completion-fill"),
  reviewSummary: document.getElementById("review-summary"),
  reviewList: document.getElementById("review-list"),
  resultList: document.getElementById("result-list"),
  scoreCard: document.getElementById("score-card"),
  dialog: document.getElementById("submit-dialog"),
  dialogMessage: document.getElementById("dialog-message"),
  confirmSubmitButton: document.getElementById("confirm-submit-button")
};

function createQuestionNavigation() {
  elements.questionGrid.replaceChildren();

  questions.forEach((question, index) => {
    const button = document.createElement("button");
    button.type = "button";
    button.className = "question-number";
    button.textContent = String(index + 1);
    button.addEventListener("click", () => {
      currentQuestion = index;
      renderQuestion();
    });
    elements.questionGrid.appendChild(button);
  });
}

function renderQuestion() {
  const question = questions[currentQuestion];
  const selectedIndex = selectedAnswers[currentQuestion];
  const isAnswered = selectedIndex !== null;

  elements.questionCount.textContent =
    `Question ${currentQuestion + 1} of ${questions.length}`;
  elements.questionNumber.textContent =
    `QUESTION ${String(currentQuestion + 1).padStart(2, "0")}`;
  elements.questionTitle.textContent = question.text;
  elements.answerStatus.textContent = isAnswered ? "Answer selected" : "Not answered";
  elements.answerStatus.classList.toggle("is-answered", isAnswered);
  elements.answerList.replaceChildren();

  question.options.forEach((option, optionIndex) => {
    const label = document.createElement("label");
    label.className = "answer-option";

    const radio = document.createElement("input");
    radio.type = "radio";
    radio.name = `question-${currentQuestion}`;
    radio.value = String(optionIndex);
    radio.checked = selectedIndex === optionIndex;
    radio.addEventListener("change", () => {
      if (radio.checked) {
        selectedAnswers[currentQuestion] = optionIndex;
        renderQuestion();
      }
    });

    const letter = document.createElement("span");
    letter.className = "option-letter";
    letter.textContent = String.fromCharCode(65 + optionIndex);

    const text = document.createElement("span");
    text.className = "option-text";
    text.textContent = option;

    const check = document.createElement("span");
    check.className = "option-check";
    check.setAttribute("aria-hidden", "true");
    check.textContent = "✓";

    label.append(radio, letter, text, check);
    elements.answerList.appendChild(label);
  });

  elements.previousButton.disabled = currentQuestion === 0;
  const isLastQuestion = currentQuestion === questions.length - 1;
  elements.nextButton.innerHTML = isLastQuestion
    ? 'Review answers <span aria-hidden="true">→</span>'
    : 'Next question <span aria-hidden="true">→</span>';

  const answered = countAnswered();
  elements.progressFill.style.width = `${(answered / questions.length) * 100}%`;
  elements.progressTrack.setAttribute("aria-valuenow", String(answered));
  updateNavigationStatus();
}

function countAnswered() {
  return selectedAnswers.filter(answer => answer !== null).length;
}

function updateNavigationStatus() {
  const buttons = elements.questionGrid.querySelectorAll("button");

  buttons.forEach((button, index) => {
    const isCurrent = index === currentQuestion;
    const isAnswered = selectedAnswers[index] !== null;
    button.classList.toggle("is-current", isCurrent);
    button.classList.toggle("is-answered", isAnswered);
    button.setAttribute("aria-current", isCurrent ? "step" : "false");

    const status = isAnswered ? "answered" : "unanswered";
    button.setAttribute("aria-label",
      `Question ${index + 1}, ${status}${isCurrent ? ", current question" : ""}`);
  });

  elements.answeredCount.textContent = `${countAnswered()} / ${questions.length}`;
  elements.completionFill.style.width = `${(countAnswered() / questions.length) * 100}%`;
}

function createReviewItem(question, index, submitted) {
  const selectedIndex = selectedAnswers[index];
  const isAnswered = selectedIndex !== null;
  const isCorrect = selectedIndex === question.correctAnswer;
  const item = document.createElement("article");
  item.className = "review-item";

  const heading = document.createElement("div");
  heading.className = "review-item-heading";

  const number = document.createElement("span");
  number.className = "review-question-number";
  number.textContent = `Question ${index + 1}`;

  const status = document.createElement("span");
  status.className = `review-status ${submitted
    ? (isCorrect ? "status-correct" : "status-incorrect")
    : (isAnswered ? "status-answered" : "status-unanswered")}`;
  status.textContent = submitted
    ? (isCorrect ? "Correct" : (isAnswered ? "Incorrect" : "Not answered"))
    : (isAnswered ? "Answered" : "Not answered");

  heading.append(number, status);

  const title = document.createElement("h3");
  title.className = "review-question-title";
  title.textContent = question.text;
  item.append(heading, title);

  const answerDetails = document.createElement("div");
  answerDetails.className = "answer-details";
  answerDetails.appendChild(createAnswerDetail(
    "Your answer",
    isAnswered ? question.options[selectedIndex] : "No answer selected",
    submitted ? (isCorrect ? "answer-correct" : "answer-incorrect") : ""
  ));

  if (submitted) {
    answerDetails.appendChild(createAnswerDetail(
      "Correct answer",
      question.options[question.correctAnswer],
      "answer-correct"
    ));
  }
  item.appendChild(answerDetails);

  if (!submitted) {
    const changeButton = document.createElement("button");
    changeButton.type = "button";
    changeButton.className = "text-button";
    changeButton.textContent = "Change answer";
    changeButton.addEventListener("click", () => {
      currentQuestion = index;
      showView("test");
      renderQuestion();
      window.scrollTo(0, 0);
    });
    item.appendChild(changeButton);
  }

  return item;
}

function createAnswerDetail(label, answer, className) {
  const detail = document.createElement("div");
  detail.className = "answer-detail";
  const detailLabel = document.createElement("span");
  detailLabel.className = "answer-detail-label";
  detailLabel.textContent = label;
  const detailAnswer = document.createElement("span");
  detailAnswer.className = `answer-detail-value ${className}`.trim();
  detailAnswer.textContent = answer;
  detail.append(detailLabel, detailAnswer);
  return detail;
}

function renderReview() {
  const unanswered = questions.length - countAnswered();
  elements.reviewSummary.replaceChildren();
  const summaryText = document.createElement("p");
  summaryText.className = unanswered ? "review-warning" : "review-ready";
  summaryText.textContent = unanswered
    ? `You have ${unanswered} unanswered ${unanswered === 1 ? "question" : "questions"}. You can still submit, but they will count as incorrect.`
    : `All ${questions.length} questions are answered. Review them below before submitting.`;
  elements.reviewSummary.appendChild(summaryText);

  elements.reviewList.replaceChildren();
  questions.forEach((question, index) => {
    elements.reviewList.appendChild(createReviewItem(question, index, false));
  });
}

function renderResults() {
  const score = questions.reduce(
    (total, question, index) => total + (selectedAnswers[index] === question.correctAnswer ? 1 : 0),
    0
  );
  const percentage = Math.round((score / questions.length) * 100);

  elements.scoreCard.replaceChildren();
  const scoreValue = document.createElement("div");
  scoreValue.className = "score-value";
  scoreValue.textContent = `${score} / ${questions.length}`;
  const scoreLabel = document.createElement("div");
  scoreLabel.className = "score-label";
  scoreLabel.textContent = "correct answers";
  const scorePercent = document.createElement("div");
  scorePercent.className = "score-percent";
  scorePercent.textContent = `${percentage}%`;
  elements.scoreCard.append(scoreValue, scoreLabel, scorePercent);

  elements.resultList.replaceChildren();
  questions.forEach((question, index) => {
    elements.resultList.appendChild(createReviewItem(question, index, true));
  });
}

function showView(view) {
  elements.testView.hidden = view !== "test";
  elements.reviewView.hidden = view !== "review";
  elements.resultsView.hidden = view !== "results";
  window.scrollTo(0, 0);
}

function submitTest() {
  isSubmitted = true;
  renderResults();
  showView("results");
}

elements.previousButton.addEventListener("click", () => {
  if (currentQuestion > 0) {
    currentQuestion--;
    renderQuestion();
  }
});

elements.nextButton.addEventListener("click", () => {
  if (currentQuestion < questions.length - 1) {
    currentQuestion++;
    renderQuestion();
  } else {
    renderReview();
    showView("review");
  }
});

document.getElementById("back-to-test-button").addEventListener("click", () => {
  currentQuestion = questions.length - 1;
  showView("test");
  renderQuestion();
});

document.getElementById("submit-test-button").addEventListener("click", () => {
  const unanswered = questions.length - countAnswered();
  elements.dialogMessage.textContent = unanswered
    ? `${unanswered} ${unanswered === 1 ? "question is" : "questions are"} unanswered. Unanswered questions count as incorrect. Once submitted, your answers cannot be changed.`
    : "Once submitted, your answers cannot be changed.";
  elements.dialog.showModal();
});

elements.confirmSubmitButton.addEventListener("click", event => {
  event.preventDefault();
  if (isSubmitted) {
    return;
  }
  elements.dialog.close();
  submitTest();
});

document.getElementById("restart-button").addEventListener("click", () => {
  if (isSubmitted) {
    selectedAnswers.fill(null);
    currentQuestion = 0;
    isSubmitted = false;
    renderQuestion();
    showView("test");
  }
});

createQuestionNavigation();
renderQuestion();
