// The API wire: shows the function that ran and every call it made.
const code = document.getElementById("code");
const calls = document.getElementById("calls");
const detail = document.getElementById("detail");
const maxCalls = 8;
const maxDetail = 1500;
let waitingForCall = false;

export function showFunction(fn) {
  code.textContent = fn.toString();
  waitingForCall = true;
}

export function showCall(call) {
  const button = document.createElement("button");
  button.type = "button";
  for (const [name, text] of [["method", call.method], ["path", shorten(call.path)], ["status", call.status], ["ms", `${call.ms} ms`]]) {
    const part = document.createElement("span");
    part.className = name;
    part.textContent = text;
    button.append(part);
  }
  button.dataset.method = call.method;
  button.dataset.ok = call.status >= 200 && call.status < 300;
  button.title = call.path;
  button.addEventListener("click", () => select(button, call));

  const line = document.createElement("li");
  line.append(button);
  calls.prepend(line);
  while (calls.children.length > maxCalls) calls.lastElementChild.remove();

  // open the function's own call, not the reload that follows it
  if (waitingForCall) {
    waitingForCall = false;
    select(button, call);
  }
}

function select(button, call) {
  for (const other of calls.querySelectorAll("[aria-pressed]")) other.removeAttribute("aria-pressed");
  button.setAttribute("aria-pressed", "true");
  detail.textContent =
    `${call.method} ${call.path}\n${call.request ? pretty(call.request) + "\n" : ""}\n${call.status}\n${pretty(call.reply) || "(empty reply)"}`;
}

const shorten = path => path.replace(/[0-9a-f]{32}/, id => `${id.slice(0, 4)}\u2026`);

function pretty(json) {
  let text = json;
  try { text = JSON.stringify(JSON.parse(json), null, 2); } catch { /* show it as it came */ }
  return text.length > maxDetail ? `${text.slice(0, maxDetail)}\n\u2026` : text;
}
