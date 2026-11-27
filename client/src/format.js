// "EmergencyCoordinator" -> "Emergency coordinator"
export function formatRole(role) {
  const words = role.replace(/([a-z])([A-Z])/g, "$1 $2").toLowerCase();
  return words.charAt(0).toUpperCase() + words.slice(1);
}

// The API sends UTC times with up to 7 fraction digits; browsers only agree on 3.
export function parseUtc(value) {
  return new Date(String(value).replace(/(\.\d{3})\d+/, "$1"));
}

export function formatDateTime(value) {
  return new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "medium" }).format(parseUtc(value));
}

export function shortId(id) {
  return id ? String(id).slice(0, 8) : "";
}

export function prettyJson(text) {
  if (!text) return "";
  try {
    return JSON.stringify(JSON.parse(text), null, 2);
  } catch {
    return text;
  }
}
