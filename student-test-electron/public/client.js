"use strict";

const state = {
  user: null,
  csrf: "",
  pendingQrToken: new URLSearchParams(location.search).get("qr"),
  attempt: null,
  currentResult: null,
  questionIndex: 0,
  results: [],
  confirmAction: null,
  testDialogMode: "create",
  editingTestId: null,
  timer: null
};

const byId = id => document.getElementById(id);
const t = (key, values) => window.StudentTestI18n.t(key, values);
const views = ["login-view", "dashboard-view", "exam-view", "review-view", "result-view"];

try {
  const savedTheme = localStorage.getItem("student-test-theme");
  document.documentElement.dataset.theme = savedTheme === "dark" ? "dark" : "light";
} catch {
  document.documentElement.dataset.theme = "light";
}
window.StudentTestI18n.applyLanguage(window.StudentTestI18n.language);

function refreshLocalizedView() {
  if (!state.user) return;
  if (byId("test-dialog").open) {
    byId("test-dialog-title").textContent = t(state.testDialogMode === "edit" ? "edit" : "createTest");
    renumberQuestionEditors();
  }
  if (byId("mfa-setup").childElementCount) renderMfaSetupLabels();
  if (!byId("exam-view").hidden && state.attempt) {
    renderExamQuestion();
  } else if (!byId("review-view").hidden && state.attempt) {
    renderReview();
  } else if (!byId("result-view").hidden && state.currentResult) {
    showResult(state.currentResult);
  } else if (!byId("dashboard-view").hidden) {
    loadDashboard().catch(error => showToast(localizeError(error.message)));
  }
}

byId("language-select").addEventListener("change", event => {
  window.StudentTestI18n.applyLanguage(event.target.value);
  refreshLocalizedView();
});

byId("theme-button").addEventListener("click", () => {
  const nextTheme = document.documentElement.dataset.theme === "dark" ? "light" : "dark";
  document.documentElement.dataset.theme = nextTheme;
  try {
    localStorage.setItem("student-test-theme", nextTheme);
  } catch {
    showToast(t("preferenceNotSaved"));
  }
  window.StudentTestI18n.applyLanguage(window.StudentTestI18n.language);
});

function localizeError(message) {
  const errorKeys = {
    "Please sign in to continue.": "unauthorized",
    "Your session has expired. Please sign in again.": "sessionExpired",
    "You do not have permission to do that.": "permissionDenied",
    "Request verification failed. Refresh and try again.": "csrfFailed",
    "Email or password is incorrect.": "wrongCredentials",
    "Too many failed sign-in attempts. Try again in 15 minutes.": "lockedOut",
    "Enter the current authenticator code.": "mfaRequired",
    "The authenticator code is invalid.": "mfaInvalid",
    "Current password is incorrect.": "currentPasswordIncorrect",
    "You have already completed this test.": "alreadyCompleted",
    "You already have an active test. Finish it before starting another.": "activeTestExists",
    "An active test session already exists.": "activeSessionExists",
    "Active test session not found.": "activeSessionMissing",
    "This QR code is invalid, expired, or already used.": "qrInvalid",
    "Only student accounts can use a test access QR code.": "onlyStudentsQr",
    "Only student accounts can start a test.": "onlyStudentsTest",
    "You cannot deactivate your own account.": "noSelfDeactivate",
    "An account with that email already exists.": "duplicateEmail",
    "This test cannot be edited while a student is taking it.": "activeEditDenied",
    "A test must contain between 1 and 200 questions.": "invalidQuestions",
    "The Excel file has no worksheet.": "excelNoWorksheet",
    "The Excel sheet may contain at most 200 questions and five columns.": "excelTooManyCells",
    "The first row must contain: Question, Option A, Option B, Option C, Correct Answer.": "excelHeaders",
    "Could not read the selected file.": "couldNotReadFile",
    "Could not generate an authenticator setup QR code.": "couldNotGenerateQr",
    "The test result is not available.": "resultUnavailable",
    "Test not found.": "testNotFound",
    "Scan a valid access QR code for this test before starting.": "qrAccessRequired",
    "Time is up. Your saved answers were submitted.": "timeUp",
    "You do not have permission to view results.": "permissionDenied",
    "Enter a valid email, first and last name, role, and a password meeting the security requirements.": "validAccountFields",
    "Active test not found.": "activeTestNotFound"
  };
  if (errorKeys[message]) return t(errorKeys[message]);
  const invalidQuestion = message.match(/^Question (\d+) must have text, exactly three options, and a valid correct answer\.$/);
  if (invalidQuestion) return t("invalidQuestion", { number: invalidQuestion[1] });
  if (message === "Enter a test title and a duration between 1 and 480 minutes.") return t("invalidTestTitle");
  if (message === "Choose an Excel file smaller than 2 MB.") return t("excelTooLarge");
  if (message.startsWith("Use at least 12 characters")) return t("passwordRequirements");
  return message;
}

function escapeHtml(value) {
  return String(value ?? "").replace(/[&<>"']/g, character => ({
    "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;"
  })[character]);
}

function showToast(message, type = "error") {
  const toast = byId("toast");
  toast.textContent = message;
  toast.className = `toast is-${type}`;
  toast.hidden = false;
  window.clearTimeout(showToast.timeout);
  showToast.timeout = window.setTimeout(() => { toast.hidden = true; }, 6000);
}

function csrfCookieValue() {
  const entry = document.cookie.split("; ").find(cookie => cookie.startsWith("student_test_csrf="));
  return entry ? decodeURIComponent(entry.slice("student_test_csrf=".length)) : state.csrf;
}

async function api(url, options = {}) {
  const headers = new Headers(options.headers || {});
  if (options.body && !(options.body instanceof FormData)) {
    headers.set("Content-Type", "application/json");
  }
  if (!["GET", "HEAD"].includes((options.method || "GET").toUpperCase())) {
    headers.set("X-CSRF-Token", csrfCookieValue());
  }
  let response;
  try {
    response = await fetch(url, { ...options, headers, credentials: "same-origin" });
  } catch (error) {
    if (error instanceof TypeError) throw new Error(t("networkError"));
    throw error;
  }
  const type = response.headers.get("content-type") || "";
  const payload = type.includes("application/json") ? await response.json() : null;
  if (!response.ok) {
    const error = new Error(payload?.error ? localizeError(payload.error) : t("requestFailed", { status: response.status }));
    error.code = payload?.code;
    error.status = response.status;
    throw error;
  }
  return payload;
}

function showView(name) {
  for (const id of views) byId(id).hidden = id !== name;
  window.scrollTo(0, 0);
}

function roleLabel(role) {
  return ({
    system_admin: t("systemAdministrator"),
    test_admin: t("testAdministrator"),
    instructor: t("instructorObserver"),
    student: t("student")
  })[role] || role;
}

async function initialize() {
  try {
    const session = await api("/api/session");
    if (!session.user) {
      showView("login-view");
      return;
    }
    state.user = session.user;
    state.csrf = session.csrfToken;
    await loadDashboard();
  } catch (error) {
    showView("login-view");
    showToast(localizeError(error.message));
  }
}

async function signIn(form) {
  const values = Object.fromEntries(new FormData(form));
  try {
    const result = await api("/api/login", {
      method: "POST",
      body: JSON.stringify(values)
    });
    state.user = result.user;
    state.csrf = result.csrfToken;
    byId("otp-field").hidden = true;
    form.elements.otp.value = "";
    await loadDashboard();
  } catch (error) {
    if (error.code === "MFA_REQUIRED") {
      byId("otp-field").hidden = false;
      form.elements.otp.focus();
    }
    showToast(error.message);
  }
}

async function loadDashboard() {
  showView("dashboard-view");
  byId("logout-button").hidden = false;
  byId("user-label").textContent = `${state.user.firstName} ${state.user.lastName} · ${roleLabel(state.user.role)}`;
  byId("welcome-title").textContent = t("welcomeUser", { name: state.user.firstName });
  byId("dashboard-subtitle").textContent = `${state.user.email} · ${roleLabel(state.user.role)}`;

  const isStudent = state.user.role === "student";
  const canManageTests = ["system_admin", "test_admin"].includes(state.user.role);
  const canViewResults = ["system_admin", "test_admin", "instructor"].includes(state.user.role);
  byId("student-tools").hidden = false;
  byId("export-my-data-button").hidden = !isStudent;
  byId("student-tests-panel").hidden = !isStudent;
  byId("student-results-panel").hidden = !isStudent;
  byId("admin-panel").hidden = !canManageTests && !canViewResults;
  byId("users-tab").hidden = state.user.role !== "system_admin";
  byId("security-tab").hidden = !["system_admin", "test_admin"].includes(state.user.role);
  byId("audit-card").hidden = state.user.role !== "system_admin";
  byId("admin-tests-tab").hidden = !canManageTests;
  byId("admin-users-tab").hidden = true;
  byId("admin-results-tab").hidden = false;
  byId("admin-security-tab").hidden = true;
  document.querySelectorAll(".tab-button").forEach(button => {
    button.hidden = (button.dataset.tab === "tests" && !canManageTests) ||
      (button.dataset.tab === "users" && state.user.role !== "system_admin") ||
      (button.dataset.tab === "security" && !["system_admin", "test_admin"].includes(state.user.role));
  });
  const defaultTab = !canManageTests && canViewResults ? "results" : "tests";
  const availableTabs = [...document.querySelectorAll(".tab-button:not([hidden])")].map(button => button.dataset.tab);
  const selectedTab = availableTabs.includes(state.activeTab) ? state.activeTab : defaultTab;
  document.querySelectorAll(".admin-tab").forEach(tab => {
    tab.hidden = tab.id !== `admin-${selectedTab}-tab`;
  });
  document.querySelectorAll(".tab-button").forEach(button => {
    const isSelected = button.dataset.tab === selectedTab;
    button.classList.toggle("is-active", isSelected);
    button.setAttribute("aria-selected", String(isSelected));
  });

  if (state.pendingQrToken) {
    const token = state.pendingQrToken;
    history.replaceState(null, "", "/");
    if (isStudent) {
      state.pendingQrToken = null;
      try {
        await api("/api/qr/claim", {
          method: "POST",
          body: JSON.stringify({ token })
        });
        showToast(t("qrConfirmed"), "success");
      } catch (error) {
        showToast(error.message);
      }
    } else {
      showToast(t("signInStudentForQr"));
    }
  }

  if (isStudent) {
    await loadStudentDashboard();
  }
  if (canManageTests) await loadAdminTests();
  if (state.user.role === "system_admin") await loadAdminUsers();
  if (canViewResults) await loadAdminResults();
}

async function loadStudentDashboard() {
  const [{ tests }, active] = await Promise.all([
    api("/api/tests"),
    api("/api/attempts/active")
  ]);
  if (active.attempt) {
    state.attempt = active.attempt;
    byId("active-attempt-panel").hidden = false;
    byId("active-attempt-panel").innerHTML =
      `<div class="panel-heading"><div><h2>${escapeHtml(t("resumeTest"))}</h2><p>${escapeHtml(active.attempt.testTitle)} — ${escapeHtml(t("testAlreadyInProgress"))}</p></div><button class="button button-primary" id="resume-attempt-button" type="button">${escapeHtml(t("resume"))} →</button></div>`;
    byId("resume-attempt-button").addEventListener("click", () => {
      state.questionIndex = 0;
      showView("exam-view");
      renderExamQuestion();
      startTimer(active.attempt.deadline);
    });
  } else {
    byId("active-attempt-panel").hidden = true;
  }

  const list = byId("student-test-list");
  list.replaceChildren();
  if (!tests.length) {
    list.textContent = t("noTests");
  } else {
    tests.forEach(test => {
      const card = document.createElement("article");
      card.className = "test-card";
      const status = test.already_completed
        ? `<span class="status-pill">${escapeHtml(t("completed"))}</span>`
        : `<button class="button button-primary" data-start-test="${test.id}" type="button">${escapeHtml(t("startTest"))} →</button>`;
      card.innerHTML = `<h3>${escapeHtml(test.title)}</h3><p>${escapeHtml(t("questionCount", { count: test.question_count }))} · ${escapeHtml(t("minutes", { count: test.duration_minutes }))}</p><div class="card-actions">${status}</div>`;
      const startButton = card.querySelector("[data-start-test]");
      if (startButton) startButton.addEventListener("click", () => startTest(test.id));
      list.appendChild(card);
    });
  }
  await loadStudentResults();
}

async function loadStudentResults() {
  const { results } = await api("/api/results");
  state.results = results;
  const body = byId("student-results-list");
  body.replaceChildren();
  results.forEach(result => {
    const row = document.createElement("tr");
    row.innerHTML = `<td>${escapeHtml(result.title)}</td><td>${result.score} / ${result.total}</td><td>${escapeHtml(formatDate(result.submittedAt))}</td><td><button class="button button-secondary" type="button">${escapeHtml(t("review"))}</button></td>`;
    row.querySelector("button").addEventListener("click", () => showResult(result));
    body.appendChild(row);
  });
  if (!results.length) {
    const row = body.insertRow();
    const cell = row.insertCell();
    cell.colSpan = 4;
    cell.className = "empty-state";
    cell.textContent = t("emptyResults");
  }
}

async function startTest(testId) {
  try {
    const { attempt } = await api("/api/attempts", {
      method: "POST",
      body: JSON.stringify({ testId })
    });
    state.attempt = {
      ...attempt,
      deadline: new Date(attempt.startedAt).getTime() + attempt.durationMinutes * 60000
    };
    state.questionIndex = 0;
    showView("exam-view");
    renderExamQuestion();
    startTimer(state.attempt.deadline);
  } catch (error) {
    showToast(error.message);
  }
}

function startTimer(deadline) {
  window.clearInterval(state.timer);
  const update = async () => {
    const remaining = Math.max(0, deadline - Date.now());
    const totalSeconds = Math.ceil(remaining / 1000);
    const minutes = Math.floor(totalSeconds / 60);
    const seconds = totalSeconds % 60;
    byId("timer-display").textContent =
      `${String(minutes).padStart(2, "0")}:${String(seconds).padStart(2, "0")}`;
    byId("timer-display").closest(".timer").classList.toggle("is-low", remaining < 5 * 60000);
    if (remaining <= 0) {
      window.clearInterval(state.timer);
      try {
        await submitAttempt();
        showToast(t("timeUp"), "success");
      } catch (error) {
        showToast(error.message);
      }
    }
  };
  update();
  state.timer = window.setInterval(update, 1000);
}

function getSelectedAnswer(position) {
  return state.attempt.answers.find(answer => answer.position === position)?.selectedIndex ?? null;
}

async function saveAnswer(position, selectedIndex) {
  const answer = state.attempt.answers.find(item => item.position === position);
  if (!answer) {
    showToast(t("invalidChoice"));
    return;
  }
  const previous = answer.selectedIndex;
  answer.selectedIndex = selectedIndex;
  try {
    await api(`/api/attempts/${encodeURIComponent(state.attempt.id)}/answers/${position}`, {
      method: "PUT",
      body: JSON.stringify({ selectedIndex })
    });
    if (!byId("exam-view").hidden) renderExamQuestion();
  } catch (error) {
    answer.selectedIndex = previous;
    showToast(error.message);
  }
}

function renderExamQuestion() {
  const attempt = state.attempt;
  if (!attempt) return;
  const question = attempt.questions[state.questionIndex];
  if (!question) return;
  byId("exam-title").textContent = attempt.testTitle;
  byId("exam-question-number").textContent = t("questionNumber", {
    current: String(state.questionIndex + 1).padStart(2, "0"),
    total: attempt.questions.length
  });
  byId("exam-question-title").textContent = question.prompt;
  byId("exam-answer-status").textContent =
    getSelectedAnswer(question.position) === null ? t("notAnswered") : t("answerSaved");
  byId("exam-answer-status").classList.toggle("is-answered", getSelectedAnswer(question.position) !== null);
  const answers = byId("exam-answer-list");
  answers.replaceChildren();
  question.options.forEach((option, index) => {
    const label = document.createElement("label");
    label.className = "answer-option";
    const input = document.createElement("input");
    input.type = "radio";
    input.name = `question-${question.position}`;
    input.value = String(index);
    input.checked = getSelectedAnswer(question.position) === index;
    input.addEventListener("change", () => saveAnswer(question.position, index));
    const text = document.createElement("span");
    text.className = "option-text";
    text.textContent = option;
    label.append(input, text);
    answers.appendChild(label);
  });
  byId("exam-previous-button").disabled = state.questionIndex === 0;
  const isLast = state.questionIndex === attempt.questions.length - 1;
  byId("exam-next-button").textContent = `${t(isLast ? "reviewAnswers" : "nextQuestion")} →`;
  const answered = attempt.answers.filter(answer => answer.selectedIndex !== null).length;
  byId("exam-answered-count").textContent = `${answered} / ${attempt.questions.length}`;
  byId("exam-completion-fill").style.width = `${(answered / attempt.questions.length) * 100}%`;
  byId("exam-progress-fill").style.width = `${(answered / attempt.questions.length) * 100}%`;

  const grid = byId("exam-question-grid");
  grid.replaceChildren();
  attempt.questions.forEach((item, index) => {
    const button = document.createElement("button");
    button.type = "button";
    button.className = "question-number";
    button.textContent = String(index + 1);
    button.classList.toggle("is-current", index === state.questionIndex);
    button.classList.toggle("is-answered", getSelectedAnswer(item.position) !== null);
    button.setAttribute("aria-label", `${t("question")} ${index + 1}${getSelectedAnswer(item.position) === null ? `, ${t("notAnswered")}` : `, ${t("answered")}`}`);
    button.addEventListener("click", () => {
      state.questionIndex = index;
      renderExamQuestion();
    });
    grid.appendChild(button);
  });
}

byId("exam-previous-button").addEventListener("click", () => {
  if (state.questionIndex > 0) {
    state.questionIndex--;
    renderExamQuestion();
  }
});

byId("exam-next-button").addEventListener("click", () => {
  if (state.questionIndex < state.attempt.questions.length - 1) {
    state.questionIndex++;
    renderExamQuestion();
  } else {
    renderReview();
    showView("review-view");
  }
});

function renderReview() {
  const unanswered = state.attempt.answers.filter(answer => answer.selectedIndex === null).length;
  byId("review-summary").textContent = unanswered
    ? t("unansweredWarning", { count: unanswered })
    : t("allAnswered");
  const list = byId("review-list");
  list.replaceChildren();
  state.attempt.questions.forEach((question, index) => {
    const selected = getSelectedAnswer(question.position);
    const card = document.createElement("article");
    card.className = "review-item";
    const chosen = selected === null ? t("noAnswerSelected") : question.options[selected];
    card.innerHTML = `<div class="review-item-head"><span>${escapeHtml(t("question").toUpperCase())} ${index + 1}</span><span>${selected === null ? escapeHtml(t("notAnswered")) : escapeHtml(t("answered"))}</span></div><h3>${escapeHtml(question.prompt)}</h3><div class="review-answer"><span>${escapeHtml(t("yourAnswer"))}</span><strong>${escapeHtml(chosen)}</strong></div><button class="text-button" type="button">${escapeHtml(t("changeAnswer"))}</button>`;
    card.querySelector("button").addEventListener("click", () => {
      state.questionIndex = index;
      showView("exam-view");
      renderExamQuestion();
    });
    list.appendChild(card);
  });
}

byId("review-back-button").addEventListener("click", () => {
  state.questionIndex = state.attempt.questions.length - 1;
  showView("exam-view");
  renderExamQuestion();
});

byId("review-submit-button").addEventListener("click", () => {
  const unanswered = state.attempt.answers.filter(answer => answer.selectedIndex === null).length;
  openConfirmation(
    t("submitConfirm"),
    unanswered
      ? t("submitLockedUnanswered", { count: unanswered })
      : t("submitLocked"),
    async () => {
      await submitAttempt();
    }
  );
});

async function submitAttempt() {
  const { result } = await api(`/api/attempts/${encodeURIComponent(state.attempt.id)}/submit`, {
    method: "POST",
    body: "{}"
  });
  window.clearInterval(state.timer);
  state.attempt = null;
  showResult(result);
}

function createResultCard(question, index) {
  const card = document.createElement("article");
  card.className = "review-item";
  const chosen = question.selectedIndex === null
    ? t("noAnswerSelected")
    : question.options[question.selectedIndex];
  const isCorrect = question.isCorrect;
  card.innerHTML = `<div class="review-item-head"><span>${escapeHtml(t("question").toUpperCase())} ${index + 1}</span><span class="${isCorrect ? "status-correct" : "status-incorrect"}">${escapeHtml(t(isCorrect ? "correct" : "incorrect"))}</span></div><h3>${escapeHtml(question.prompt)}</h3><div class="review-answer ${isCorrect ? "is-correct" : "is-incorrect"}"><span>${escapeHtml(t("yourAnswer"))}</span><strong>${escapeHtml(chosen)}</strong></div><div class="review-answer is-correct"><span>${escapeHtml(t("correctAnswer"))}</span><strong>${escapeHtml(question.options[question.correctIndex])}</strong></div>`;
  return card;
}

function showResult(result) {
  if (!result) {
    showToast(t("resultUnavailable"));
    return;
  }
  state.currentResult = result;
  byId("result-score").textContent = t("submittedResult", { score: result.score, total: result.total });
  const list = byId("result-review-list");
  list.replaceChildren();
  result.questions.forEach((question, index) => list.appendChild(createResultCard(question, index)));
  showView("result-view");
}

byId("result-back-button").addEventListener("click", async () => {
  showView("dashboard-view");
  if (state.user.role === "student") await loadStudentDashboard();
});

function formatDate(value) {
  if (!value) return "—";
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString(window.StudentTestI18n.language);
}

async function loadAdminTests() {
  const { tests } = await api("/api/admin/tests");
  const list = byId("admin-test-list");
  list.replaceChildren();
  tests.forEach(test => {
    const card = document.createElement("article");
    card.className = "test-card";
    card.innerHTML = `<div class="card-heading"><h3>${escapeHtml(test.title)}</h3><span class="status-pill ${test.active ? "" : "inactive"}">${escapeHtml(t(test.active ? "statusActive" : "statusInactive"))}</span></div><p>${escapeHtml(t("questionCount", { count: test.questions.length }))} · ${escapeHtml(t("minutes", { count: test.duration_minutes }))}</p><div class="card-actions"></div>`;
    const actions = card.querySelector(".card-actions");
    if (test.active) {
      actions.append(
        makeButton(t("edit"), "button button-secondary", () => openTestEditor(test)),
        makeButton(t("createQr"), "button button-secondary", () => createQr(test)),
        makeButton(t("archive"), "button button-secondary", () => archiveTest(test))
      );
    } else {
      actions.appendChild(makeButton(t("restore"), "button button-secondary", () => restoreTest(test)));
    }
    list.appendChild(card);
  });
  if (!tests.length) {
    const empty = document.createElement("p");
    empty.className = "empty-state";
    empty.textContent = t("noTests");
    list.appendChild(empty);
  }
}

function makeButton(text, className, handler) {
  const button = document.createElement("button");
  button.type = "button";
  button.className = className;
  button.textContent = text;
  button.addEventListener("click", handler);
  return button;
}

function addQuestionEditor(question = { prompt: "", options: ["", "", ""], correctIndex: 0 }) {
  const container = byId("question-editor");
  const index = container.children.length;
  const card = document.createElement("div");
  card.className = "question-editor-item";
  card.innerHTML = `<label><span class="question-editor-label"></span><input class="editor-prompt" maxlength="2000" required></label><div class="question-editor-options">${[0, 1, 2].map(option => `<label><span class="option-editor-label"></span><input class="editor-option" maxlength="500" required></label>`).join("")}</div><label><span class="correct-answer-label"></span><select class="editor-correct"><option value="0"></option><option value="1"></option><option value="2"></option></select></label><button class="text-button remove-question-button" type="button"></button>`;
  card.querySelector(".editor-prompt").value = question.prompt;
  card.querySelectorAll(".editor-option").forEach((input, optionIndex) => {
    input.value = question.options[optionIndex] || "";
  });
  card.querySelector(".editor-correct").value = String(question.correctIndex || 0);
  card.querySelector(".remove-question-button").addEventListener("click", () => {
    if (container.children.length <= 1) return showToast(t("atLeastOneQuestion"));
    card.remove();
    renumberQuestionEditors();
  });
  container.appendChild(card);
  renumberQuestionEditors();
}

function renumberQuestionEditors() {
  [...byId("question-editor").children].forEach((card, index) => {
    card.querySelector(".question-editor-label").textContent = t("questionEditor", { number: index + 1 });
    card.querySelectorAll(".option-editor-label").forEach((label, optionIndex) => {
      label.textContent = t("option", { letter: String.fromCharCode(65 + optionIndex) });
    });
    card.querySelector(".correct-answer-label").textContent = t("correctAnswerLabel");
    card.querySelectorAll(".editor-correct option").forEach((option, optionIndex) => {
      option.textContent = t("option", { letter: String.fromCharCode(65 + optionIndex) });
    });
    card.querySelector(".remove-question-button").textContent = t("removeQuestion");
  });
}

function openTestEditor(test = null) {
  state.testDialogMode = test ? "edit" : "create";
  state.editingTestId = test?.id || null;
  byId("test-dialog-title").textContent = t(test ? "edit" : "createTest");
  const form = byId("test-form");
  form.elements.title.value = test?.title || "";
  form.elements.durationMinutes.value = test?.duration_minutes || 60;
  byId("question-editor").replaceChildren();
  (test?.questions || [{ prompt: "", options: ["", "", ""], correctIndex: 0 }])
    .forEach(addQuestionEditor);
  byId("test-dialog").showModal();
}

byId("new-test-button").addEventListener("click", () => openTestEditor());
byId("add-question-button").addEventListener("click", () => addQuestionEditor());

byId("test-form").addEventListener("submit", async event => {
  event.preventDefault();
  const form = event.currentTarget;
  const questions = [...byId("question-editor").children].map(card => ({
    prompt: card.querySelector(".editor-prompt").value,
    options: [...card.querySelectorAll(".editor-option")].map(input => input.value),
    correctIndex: Number(card.querySelector(".editor-correct").value)
  }));
  const payload = JSON.stringify({
    title: form.elements.title.value,
    durationMinutes: Number(form.elements.durationMinutes.value),
    questions
  });
  try {
    await api(state.testDialogMode === "edit"
      ? `/api/admin/tests/${state.editingTestId}`
      : "/api/admin/tests", {
      method: state.testDialogMode === "edit" ? "PUT" : "POST",
      body: payload
    });
    byId("test-dialog").close();
    await loadAdminTests();
    showToast(t("testSaved"), "success");
  } catch (error) {
    showToast(error.message);
  }
});

async function archiveTest(test) {
  openConfirmation(t("archiveTest"), t("archiveDescription", { title: test.title }), async () => {
    await api(`/api/admin/tests/${test.id}`, { method: "DELETE", body: "{}" });
    await loadAdminTests();
  });
}

async function restoreTest(test) {
  try {
    await api(`/api/admin/tests/${test.id}/active`, {
      method: "PATCH",
      body: JSON.stringify({ active: true })
    });
    await loadAdminTests();
    showToast(t("testRestored"), "success");
  } catch (error) {
    showToast(error.message);
  }
}

async function createQr(test) {
  try {
    const result = await api(`/api/admin/tests/${test.id}/qr`, {
      method: "POST",
      body: JSON.stringify({ lifetimeMinutes: 30 })
    });
    const dialog = byId("confirm-dialog");
    byId("confirm-title").textContent = t("qrTitle");
    byId("confirm-message").innerHTML = `<div class="qr-output"><img src="${result.qrDataUrl}" alt="${escapeHtml(t("qrTitle"))}: ${escapeHtml(test.title)}"><strong>${escapeHtml(test.title)}</strong><span>${escapeHtml(t("qrExpires", { date: formatDate(new Date(result.expiresAt).toISOString()) }))}</span><a href="${escapeHtml(result.url)}">${escapeHtml(result.url)}</a><span>${escapeHtml(t("qrOneTime"))}</span></div>`;
    byId("confirm-action-button").hidden = true;
    dialog.showModal();
  } catch (error) {
    showToast(error.message);
  }
}

byId("excel-import-input").addEventListener("change", async event => {
  const file = event.target.files[0];
  if (!file) return;
  if (!file.name.toLowerCase().endsWith(".xlsx") || file.size > 2 * 1024 * 1024) {
    showToast(t("invalidFile"));
    event.target.value = "";
    return;
  }
  const title = window.prompt(t("excelTitlePrompt"), file.name.replace(/\.xlsx$/i, ""));
  if (!title) {
    event.target.value = "";
    return;
  }
  try {
    const base64 = await fileToBase64(file);
    await api("/api/admin/tests/import", {
      method: "POST",
      body: JSON.stringify({ title, durationMinutes: 60, spreadsheetBase64: base64 })
    });
    await loadAdminTests();
    showToast(t("testImported"), "success");
  } catch (error) {
    showToast(error.message);
  } finally {
    event.target.value = "";
  }
});

function fileToBase64(file) {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result).split(",")[1]);
    reader.onerror = () => reject(new Error("Could not read the selected file."));
    reader.readAsDataURL(file);
  });
}

async function loadAdminUsers() {
  const { users } = await api("/api/admin/users");
  const body = byId("admin-user-list");
  body.replaceChildren();
  users.forEach(user => {
    const row = document.createElement("tr");
    const activeLabel = user.active ? t("statusActive") : t("statusInactive");
    row.innerHTML = `<td>${escapeHtml(user.first_name)} ${escapeHtml(user.last_name)}</td><td>${escapeHtml(user.email)}</td><td>${escapeHtml(user.student_id || "—")}</td><td>${escapeHtml(roleLabel(user.role))}${user.mfa_enabled ? " · MFA" : ""}</td><td><span class="status-pill ${user.active ? "" : "inactive"}">${activeLabel}</span></td><td></td>`;
    if (user.id !== state.user.id) {
      row.lastElementChild.appendChild(makeButton(t("resetPassword"), "button button-secondary", () => resetUserPassword(user)));
      row.lastElementChild.appendChild(makeButton(
        t(user.active ? "deactivate" : "activate"),
        "button button-secondary",
        () => toggleUser(user)
      ));
    }
    body.appendChild(row);
  });
  if (!users.length) {
    const row = body.insertRow();
    const cell = row.insertCell();
    cell.colSpan = 6;
    cell.className = "empty-state";
    cell.textContent = t("noUsers");
  }
}

byId("user-create-form").addEventListener("submit", async event => {
  event.preventDefault();
  const form = event.currentTarget;
  const user = Object.fromEntries(new FormData(form));
  try {
    await api("/api/admin/users", { method: "POST", body: JSON.stringify(user) });
    form.reset();
    await loadAdminUsers();
    showToast(t("accountCreated"), "success");
  } catch (error) {
    showToast(error.message);
  }
});

async function toggleUser(user) {
  openConfirmation(t(user.active ? "deactivateAccount" : "activateAccount"),
    `${user.first_name} ${user.last_name} (${user.email})`,
    async () => {
      await api(`/api/admin/users/${user.id}/active`, {
        method: "PATCH",
        body: JSON.stringify({ active: !user.active })
      });
      await loadAdminUsers();
    });
}

async function resetUserPassword(user) {
  const password = window.prompt(t("temporaryPasswordPrompt", { email: user.email }));
  if (password === null) return;
  try {
    await api(`/api/admin/users/${user.id}/password`, {
      method: "PATCH",
      body: JSON.stringify({ password })
    });
    showToast(t("passwordReset"), "success");
  } catch (error) {
    showToast(error.message);
  }
}

async function loadAdminResults(search = "") {
  const { results } = await api(`/api/results?search=${encodeURIComponent(search)}`);
  const body = byId("admin-results-list");
  body.replaceChildren();
  results.forEach(result => {
    const row = document.createElement("tr");
    row.innerHTML = `<td>${escapeHtml(result.student.first_name)} ${escapeHtml(result.student.last_name)}<br><span class="muted">${escapeHtml(result.student.email)}</span></td><td>${escapeHtml(result.title)}</td><td>${result.score} / ${result.total}</td><td>${escapeHtml(formatDate(result.startedAt))}</td><td>${escapeHtml(formatDate(result.submittedAt))}</td>`;
    body.appendChild(row);
  });
  if (!results.length) {
    const row = body.insertRow();
    const cell = row.insertCell();
    cell.colSpan = 5;
    cell.className = "empty-state";
    cell.textContent = t("noResults");
  }
}

byId("results-filter-form").addEventListener("submit", event => {
  event.preventDefault();
  loadAdminResults(new FormData(event.currentTarget).get("search") || "").catch(error => showToast(error.message));
});
byId("results-filter-form").addEventListener("reset", () => {
  window.setTimeout(() => loadAdminResults().catch(error => showToast(error.message)), 0);
});

document.querySelectorAll(".tab-button").forEach(button => button.addEventListener("click", () => {
  state.activeTab = button.dataset.tab;
  document.querySelectorAll(".tab-button").forEach(tab => {
    tab.classList.toggle("is-active", tab === button);
    tab.setAttribute("aria-selected", String(tab === button));
  });
  document.querySelectorAll(".admin-tab").forEach(tab => { tab.hidden = tab.id !== `admin-${button.dataset.tab}-tab`; });
}));

byId("change-password-button").addEventListener("click", async () => {
  const currentPassword = window.prompt(t("currentPasswordPrompt"));
  if (currentPassword === null) return;
  const newPassword = window.prompt(t("newPasswordPrompt"));
  if (newPassword === null) return;
  try {
    await api("/api/password", {
      method: "POST",
      body: JSON.stringify({ currentPassword, newPassword })
    });
    showToast(t("passwordChanged"), "success");
  } catch (error) {
    showToast(error.message);
  }
});

byId("export-my-data-button").addEventListener("click", async () => {
  try {
    const data = await api("/api/me/export");
    downloadFile(`student-test-data-${Date.now()}.json`, JSON.stringify(data, null, 2), "application/json");
  } catch (error) {
    showToast(error.message);
  }
});

function downloadFile(filename, contents, type) {
  const url = URL.createObjectURL(new Blob([contents], { type }));
  const link = document.createElement("a");
  link.href = url;
  link.download = filename;
  link.click();
  URL.revokeObjectURL(url);
}

function renderMfaSetupLabels() {
  const setup = state.mfaSetup;
  if (!setup) return;
  const container = byId("mfa-setup");
  const enteredOtp = byId("mfa-confirm-code")?.value || "";
  container.innerHTML = `<img src="${setup.qrDataUrl}" alt="${escapeHtml(t("authenticatorQr"))}"><p>${escapeHtml(t("scanAuthenticator"))}</p><code class="mfa-secret">${escapeHtml(setup.secret)}</code><label>${escapeHtml(t("authenticatorCode"))}<input id="mfa-confirm-code" inputmode="numeric" autocomplete="one-time-code"></label><button class="button button-primary" id="mfa-enable-button" type="button">${escapeHtml(t("enableMfa"))}</button>`;
  byId("mfa-confirm-code").value = enteredOtp;
  byId("mfa-enable-button").addEventListener("click", async () => {
    try {
      await api("/api/mfa/enable", {
        method: "POST",
        body: JSON.stringify({ otp: byId("mfa-confirm-code").value })
      });
      state.mfaSetup = null;
      container.replaceChildren();
      container.hidden = true;
      showToast(t("mfaEnabled"), "success");
      await loadAdminUsers();
    } catch (error) {
      showToast(error.message);
    }
  });
}

byId("mfa-setup-button").addEventListener("click", async () => {
  try {
    state.mfaSetup = await api("/api/mfa/setup", { method: "POST", body: "{}" });
    const container = byId("mfa-setup");
    container.hidden = false;
    renderMfaSetupLabels();
  } catch (error) {
    showToast(error.message);
  }
});

byId("retention-button").addEventListener("click", () => {
  openConfirmation(t("runRetention"), t("retentionDescription"), async () => {
    const result = await api("/api/admin/retention/run", { method: "POST", body: "{}" });
    showToast(t("retentionComplete", { count: result.anonymizedUsers }), "success");
  });
});

byId("audit-button").addEventListener("click", async () => {
  try {
    const { events } = await api("/api/admin/audit");
    byId("audit-output").textContent = events.map(event =>
      `${event.created_at} | ${event.event_type} | ${event.email || "system"} | ${JSON.stringify(event.details)}`
    ).join("\n");
    byId("audit-output").hidden = false;
  } catch (error) {
    showToast(error.message);
  }
});

function openConfirmation(title, message, action) {
  state.confirmAction = action;
  byId("confirm-title").textContent = title;
  byId("confirm-message").textContent = message;
  byId("confirm-action-button").hidden = false;
  byId("confirm-dialog").showModal();
}

byId("confirm-action-button").addEventListener("click", async event => {
  event.preventDefault();
  const action = state.confirmAction;
  state.confirmAction = null;
  byId("confirm-dialog").close();
  if (!action) return;
  try {
    await action();
  } catch (error) {
    showToast(error.message);
  }
});

byId("confirm-dialog").addEventListener("close", () => {
  if (byId("confirm-action-button").hidden) {
    byId("confirm-action-button").hidden = false;
  }
  state.confirmAction = null;
});

byId("login-form").addEventListener("submit", event => {
  event.preventDefault();
  signIn(event.currentTarget);
});

byId("logout-button").addEventListener("click", async () => {
  try {
    await api("/api/logout", { method: "POST", body: "{}" });
    state.user = null;
    state.csrf = "";
    showView("login-view");
    byId("logout-button").hidden = true;
  } catch (error) {
    showToast(error.message);
  }
});

initialize().catch(error => showToast(error.message));
