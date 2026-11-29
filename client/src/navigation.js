// The menu. An item with a `permission` is shown only to users who have that permission.
export const NAV_ITEMS = [
  { to: "/", label: "Dashboard", end: true },
  { to: "/help/new", label: "Ask for help", permission: "requests.create" },
  { to: "/requests", label: "My requests", permission: "requests.create" },
  { to: "/review", label: "Review queue", permission: "requests.review" },
  { to: "/work", label: "Active work", permission: "resources.allocate" },
  { to: "/shelters", label: "Manage shelters", permission: "shelters.manage" },
  { to: "/stock", label: "Manage stock", permission: "resources.manage" },
  { to: "/volunteers", label: "Volunteers", permission: "volunteers.manage" },
  { to: "/volunteer-tasks", label: "Volunteer tasks", permission: "volunteers.manage" },
  { to: "/donations", label: "Donations", permission: "donations.manage" },
  { to: "/campaigns", label: "Campaigns", permission: "donations.manage" },
  { to: "/safe-places", label: "Safe places" },
  { to: "/messages", label: "Messages" },
  { to: "/reports", label: "Reports", permission: "reports.view" },
  { to: "/crises", label: "Crisis events", permission: "crises.manage" },
  { to: "/admin/users", label: "Users and roles", permission: "users.manage" },
  { to: "/admin/organisations", label: "Organisations", permission: "users.manage" },
  { to: "/audit", label: "Audit log", permission: "audit.read" }
];
