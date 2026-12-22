// Draws the board and turns clicks and drags into calls from api.js.
import { loadBoard, moveCard } from "./api.js";
import { showFunction } from "./panel.js";

const $ = id => document.getElementById(id);
const columns = ["todo", "doing", "done"];
const names = { todo: "To do", doing: "Doing", done: "Done" };
const labels = { research: "Research", build: "Build", write: "Write", test: "Test" };

let cards = [];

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
  if (action === "edit") return;
  const target = columns[columns.indexOf(card.column) + (action === "forward" ? 1 : -1)];
  run(moveCard, card.id, target, cardsIn(target).length);
});

$("reload").addEventListener("click", () => run(loadBoard));

run(loadBoard);
