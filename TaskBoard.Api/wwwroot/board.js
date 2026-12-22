// Draws the board and turns clicks and drags into calls from api.js.
import { loadBoard, addCard, editCard, moveCard, deleteCard } from "./api.js";
import { showFunction } from "./panel.js";

const $ = id => document.getElementById(id);
const columns = ["todo", "doing", "done"];
const names = { todo: "To do", doing: "Doing", done: "Done" };
const labels = { research: "Research", build: "Build", write: "Write", test: "Test" };
const editor = $("editor");
const form = $("editor-form");
const dropLine = Object.assign(document.createElement("li"), { className: "drop-line" });

let cards = [];
let editing = null;   // the card open in the editor, null when adding
let dragged = null;   // the card being dragged

// Runs one API function, then reloads so the page always shows what the database holds.
async function run(action, ...values) {
  showFunction(action);
  let problem = "";
  try {
    const result = await action(...values);
    if (action === loadBoard) cards = result;
  } catch (error) {
    problem = error.message;
  }
  if (action !== loadBoard) {
    try { cards = await loadBoard(); } catch (error) { problem ||= error.message; }
  }
  draw();
  notice(problem);
  return problem;
}

function draw() {
  const focused = document.activeElement?.closest?.(".card");
  const focusedAction = document.activeElement?.dataset?.action;

  for (const section of document.querySelectorAll(".column")) {
    const own = cardsIn(section.dataset.column);
    section.querySelector(".count").textContent = own.length;
    section.querySelector(".cards").replaceChildren(...own.map(draft));
  }
  const done = cardsIn("done").length;
  $("progress-text").textContent = cards.length ? `${done} of ${cards.length} done` : "No cards yet";
  $("progress-bar").style.width = `${cards.length ? (done / cards.length) * 100 : 0}%`;

  if (focused) {
    const again = document.querySelector(`[data-id="${focused.dataset.id}"]`);
    const button = again?.querySelector(`[data-action="${focusedAction}"]`);
    (button?.disabled ? again.querySelector(".title") : button)?.focus();
  }
}

function draft(card) {
  const item = $("card-template").content.firstElementChild.cloneNode(true);
  item.dataset.id = card.id;
  item.dataset.label = card.label;
  item.querySelector(".title").textContent = card.title;
  item.querySelector(".label").textContent = labels[card.label] ?? "";

  const due = item.querySelector(".due");
  if (card.dueDate) {
    const late = card.column !== "done" && card.dueDate < new Date().toLocaleDateString("en-CA");
    const day = new Date(`${card.dueDate}T00:00`).toLocaleDateString("en-GB", { day: "numeric", month: "short", year: "numeric" });
    due.dateTime = card.dueDate;
    due.textContent = `${late ? "Overdue" : "Due"} ${day}`;
    due.classList.toggle("late", late);
  }

  const place = columns.indexOf(card.column);
  for (const [action, target] of [["back", columns[place - 1]], ["forward", columns[place + 1]]]) {
    const button = item.querySelector(`[data-action="${action}"]`);
    button.disabled = !target;
    button.setAttribute("aria-label", target ? `Move "${card.title}" to ${names[target]}` : "No column on this side");
  }
  return item;
}

const cardsIn = column => cards.filter(card => card.column === column);

function notice(text) {
  $("notice").textContent = text;
}

// Clicks on cards
$("board").addEventListener("click", event => {
  const action = event.target.dataset.action;
  const card = cards.find(c => c.id === event.target.closest(".card")?.dataset.id);
  if (!action || !card) return;
  if (action === "edit") return openEditor(card);
  const target = columns[columns.indexOf(card.column) + (action === "forward" ? 1 : -1)];
  run(moveCard, card.id, target, cardsIn(target).length);
});

// Drag and drop
$("board").addEventListener("dragstart", event => {
  const item = event.target.closest(".card");
  dragged = cards.find(card => card.id === item?.dataset.id) ?? null;
  if (!dragged) return;
  event.dataTransfer.effectAllowed = "move";
  event.dataTransfer.setData("text/plain", dragged.title);
  item.classList.add("dragging");
});

// Both events must be accepted, or the browser refuses a drop made right after entering another element.
for (const type of ["dragenter", "dragover"]) {
  $("board").addEventListener(type, event => {
    const list = event.target.closest?.(".column")?.querySelector(".cards");
    if (!dragged || !list) return;
    event.preventDefault();
    const below = [...list.querySelectorAll(".card:not(.dragging)")].find(item => {
      const box = item.getBoundingClientRect();
      return event.clientY < box.top + box.height / 2;
    });
    list.insertBefore(dropLine, below ?? null);
  });
}

$("board").addEventListener("drop", event => {
  const list = dropLine.parentElement;
  if (!dragged || !list) return;
  event.preventDefault();
  const column = list.closest(".column").dataset.column;
  const before = [...list.children].slice(0, [...list.children].indexOf(dropLine));
  const index = before.filter(item => !item.classList.contains("dragging")).length;
  const unmoved = column === dragged.column && index === cardsIn(column).indexOf(dragged);
  if (!unmoved) run(moveCard, dragged.id, column, index);
});

$("board").addEventListener("dragend", () => {
  dragged = null;
  dropLine.remove();
  document.querySelector(".dragging")?.classList.remove("dragging");
});

// Add, edit and delete
function openEditor(card) {
  editing = card;
  $("editor-title").textContent = card ? "Edit card" : "Add a card";
  $("delete-card").hidden = !card;
  $("editor-problem").textContent = "";
  form.reset();
  if (card) {
    form.elements.title.value = card.title;
    form.elements.label.value = card.label;
    form.elements.dueDate.value = card.dueDate ?? "";
  }
  editor.showModal();
}

async function finishEditing(action, ...values) {
  const buttons = form.querySelectorAll("button");
  buttons.forEach(button => button.disabled = true);
  const problem = await run(action, ...values);
  buttons.forEach(button => button.disabled = false);
  $("editor-problem").textContent = problem;
  if (!problem) editor.close();
}

form.addEventListener("submit", event => {
  event.preventDefault();
  const { title, label, dueDate } = form.elements;
  const card = { title: title.value, label: label.value, dueDate: dueDate.value || null };
  if (editing) finishEditing(editCard, editing.id, card);
  else finishEditing(addCard, card);
});

$("delete-card").addEventListener("click", () => finishEditing(deleteCard, editing.id));
$("cancel").addEventListener("click", () => editor.close());
$("new-card").addEventListener("click", () => openEditor(null));
$("reload").addEventListener("click", () => run(loadBoard));

run(loadBoard);
