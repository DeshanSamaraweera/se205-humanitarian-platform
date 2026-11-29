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

// "Just now", "12 min", "5 h", "3 days"
export function formatAge(value) {
  const minutes = Math.max(0, Math.round((Date.now() - parseUtc(value).getTime()) / 60000));
  if (minutes < 1) return "Just now";
  if (minutes < 60) return `${minutes} min`;
  const hours = Math.floor(minutes / 60);
  if (hours < 48) return `${hours} h`;
  return `${Math.floor(hours / 24)} days`;
}

export function snippet(text, length = 120) {
  return text.length > length ? `${text.slice(0, length).trimEnd()}…` : text;
}

export function percent(confidence) {
  return `${Math.round(Number(confidence) * 100)}%`;
}

// 45 -> "45 min", 135 -> "2 h 15 min"
export function formatMinutes(minutes) {
  if (minutes == null) return "No data yet";
  const total = Math.round(minutes);
  if (total < 60) return `${total} min`;
  const hours = Math.floor(total / 60);
  const rest = total % 60;
  return rest === 0 ? `${hours} h` : `${hours} h ${rest} min`;
}

// 12500 -> "$12,500.00". The prototype records everything in one currency.
export function formatMoney(value) {
  return new Intl.NumberFormat("en-US", { style: "currency", currency: "USD" }).format(value ?? 0);
}
