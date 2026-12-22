// The functions that call the service. Each one makes exactly one API call.
import { showCall } from "./panel.js";

// The service serves this page itself on this PC and on Beanstalk. Anywhere else, such as GitHub Pages,
// calls go to the service's HTTPS address.
const sameSite = location.hostname === "localhost" || location.hostname.endsWith(".elasticbeanstalk.com");
const service = sameSite ? "" : "https://eicfrarc65.execute-api.us-east-1.amazonaws.com";

export async function loadBoard() {
  const response = await send("/api/cards", { method: "GET" });
  return response.json();
}

export async function addCard(card) {
  const response = await send("/api/cards", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(card)
  });
  return response.json();
}

export async function editCard(id, card) {
  const response = await send(`/api/cards/${id}`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(card)
  });
  return response.json();
}

export async function moveCard(id, column, index) {
  const response = await send(`/api/cards/${id}/move`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ column, index })
  });
  return response.json();
}

export async function deleteCard(id) {
  await send(`/api/cards/${id}`, { method: "DELETE" });
}

// fetch(), plus a line on the API wire and a readable error when the call fails.
async function send(path, options) {
  const call = { method: options.method, path, request: options.body, status: "failed", reply: "" };
  const started = performance.now();
  try {
    const response = await fetch(service + path, options);
    call.status = response.status;
    call.reply = await response.clone().text();
    if (!response.ok) throw new Error(explain(response.status, call.reply));
    return response;
  } catch (error) {
    // fetch() itself throws a TypeError when there is no answer at all
    throw error instanceof TypeError ? new Error("Couldn't reach the service. Check your connection and try again.") : error;
  } finally {
    call.ms = Math.round(performance.now() - started);
    showCall(call);
  }
}

function explain(status, reply) {
  if (status === 429) return "Too many requests. Wait a minute and try again.";
  try {
    const { error } = JSON.parse(reply);
    if (error) return error;
  } catch { /* the reply was not JSON */ }
  return `The service had a problem (${status}). Try again.`;
}
