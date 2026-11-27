// The menu. An item with a `permission` is shown only to users who have that permission.
export const NAV_ITEMS = [
  { to: "/", label: "Dashboard", end: true },
  { to: "/audit", label: "Audit log", permission: "audit.read" }
];
