"use strict";

// Demonstration questions. Replace these examples with your own.
// Keep exactly three options in each question.
const questions = [
  { text: "Which planet is known as the Red Planet?", options: ["Venus", "Mars", "Jupiter"] },
  { text: "What is the result of 8 × 7?", options: ["54", "56", "64"] },
  { text: "Which gas do plants absorb from the atmosphere?", options: ["Oxygen", "Nitrogen", "Carbon dioxide"] },
  { text: "Which is the largest ocean on Earth?", options: ["Atlantic Ocean", "Indian Ocean", "Pacific Ocean"] },
  { text: "Which of these is a prime number?", options: ["21", "23", "27"] }
];

// Interface state only: no grading or answer evaluation.
let currentQuestion = 0;
const selectedAnswers = Array(questions.length).fill(null);

const elements = {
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
  completionFill: document.getElementById("completion-fill")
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

    radio.addEventListener("change", () => {
      if (radio.checked) {
        selectedAnswers[currentQuestion] = optionIndex;
        renderQuestion();
      }
    });

    label.append(radio, letter, text, check);
    elements.answerList.appendChild(label);
  });

  elements.previousButton.disabled = currentQuestion === 0;
  const isLastQuestion = currentQuestion === questions.length - 1;
  elements.nextButton.disabled = isLastQuestion;
  elements.nextButton.innerHTML = isLastQuestion
    ? "Last question"
    : 'Next question <span aria-hidden="true">→</span>';

  const progress = ((currentQuestion + 1) / questions.length) * 100;
  elements.progressFill.style.width = `${progress}%`;
  elements.progressTrack.setAttribute("aria-valuenow", String(currentQuestion + 1));

  updateNavigationStatus();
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

  const answered = selectedAnswers.filter(answer => answer !== null).length;
  elements.answeredCount.textContent = `${answered} / ${questions.length}`;
  elements.completionFill.style.width = `${(answered / questions.length) * 100}%`;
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
  }
});

// Timer remains a placeholder: no countdown is implemented.
createQuestionNavigation();
renderQuestion();
