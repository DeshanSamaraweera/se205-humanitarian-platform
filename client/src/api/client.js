const BASE_URL = (import.meta.env.VITE_API_URL ?? "http://localhost:5080").replace(/\/$/, "");

let currentToken = null;
let unauthorizedHandler = null;

// Set synchronously by the auth provider so the very first request already carries the token.
export function setToken(token) {
  currentToken = token;
}

export function setUnauthorizedHandler(handler) {
  unauthorizedHandler = handler;
}

export class ApiError extends Error {
  constructor(status, problem) {
    super(messageFor(status, problem));
    this.name = "ApiError";
    this.status = status;
    // Field errors from the API, keyed by lower-case field name: { password: ["..."] }
    this.errors = normaliseErrors(problem && problem.errors);
  }
}

function messageFor(status, problem) {
  if (problem && problem.detail) return problem.detail;
  if (status === 401) return "Your session has ended. Sign in again.";
  if (status === 403) return "You don't have permission to do that.";
  if (status === 429) return "Too many attempts. Wait a minute, then try again.";
  if (problem && problem.title) return problem.title;
  return `The request failed (error ${status}). Try again.`;
}

function normaliseErrors(errors) {
  if (!errors || typeof errors !== "object") return {};
  return Object.fromEntries(
    Object.entries(errors).map(([field, messages]) => [
      field.toLowerCase(),
      Array.isArray(messages) ? messages : [String(messages)]
    ])
  );
}

export async function request(path, { method = "GET", body, auth = true } = {}) {
  const headers = { Accept: "application/json" };
  if (body !== undefined) headers["Content-Type"] = "application/json";

  const sentToken = auth ? currentToken : null;
  if (sentToken) headers.Authorization = `Bearer ${sentToken}`;

  let response;
  try {
    response = await fetch(`${BASE_URL}${path}`, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body)
    });
  } catch {
    throw new ApiError(0, { detail: "Cannot reach the server. Check that the API is running, then try again." });
  }

  const text = await response.text();
  let data = null;
  if (text) {
    try {
      data = JSON.parse(text);
    } catch {
      data = null;
    }
  }

  if (response.status === 401 && sentToken && unauthorizedHandler) unauthorizedHandler();
  if (!response.ok) throw new ApiError(response.status, data);
  return data;
}
