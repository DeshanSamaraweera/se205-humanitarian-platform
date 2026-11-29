// The menu, in groups. An item with a `permission` is shown only to people who have it, and a group with no
// visible items is hidden. `hint` is the one-line description shown on the dashboard.
export const NAV_GROUPS = [
  {
    label: null,
    items: [
      { to: "/", label: "Dashboard", end: true },
      { to: "/messages", label: "Messages", hint: "Updates about your requests" }
    ]
  },
  {
    label: "Get help",
    items: [
      { to: "/help/new", label: "Ask for help", permission: "requests.create", hint: "Tell us what you need" },
      { to: "/requests", label: "My requests", permission: "requests.create", hint: "Follow what is happening" },
      { to: "/safe-places", label: "Safe places", hint: "Open shelters and free places" }
    ]
  },
  {
    label: "Respond",
    items: [
      { to: "/review", label: "Review queue", permission: "requests.review", hint: "Decide on assessed requests" },
      { to: "/work", label: "Active work", permission: "resources.allocate", hint: "Allocate, dispatch and deliver" },
      { to: "/crises", label: "Crisis events", permission: "crises.manage", hint: "Responses and operational areas" }
    ]
  },
  {
    label: "Resources",
    items: [
      { to: "/shelters", label: "Manage shelters", permission: "shelters.manage", hint: "Capacity and facilities" },
      { to: "/stock", label: "Manage stock", permission: "resources.manage", hint: "What is held where" },
      { to: "/volunteers", label: "Volunteers", permission: "volunteers.manage", hint: "Skills, availability, verification" },
      { to: "/volunteer-tasks", label: "Volunteer tasks", permission: "volunteers.manage", hint: "Match, assign, record hours" }
    ]
  },
  {
    label: "Funding",
    items: [
      { to: "/donations", label: "Donations", permission: "donations.manage", hint: "Record gifts, review flagged ones" },
      { to: "/campaigns", label: "Campaigns", permission: "donations.manage", hint: "Goals and spending" }
    ]
  },
  {
    label: "Insight",
    items: [
      { to: "/reports", label: "Reports", permission: "reports.view", hint: "How the response is going" },
      { to: "/audit", label: "Audit log", permission: "audit.read", hint: "Who did what, and when" }
    ]
  },
  {
    label: "Administration",
    items: [
      { to: "/admin/users", label: "Users and roles", permission: "users.manage", hint: "Accounts and permissions" },
      { to: "/admin/organisations", label: "Organisations", permission: "users.manage", hint: "Agencies and partners" }
    ]
  }
];

// The groups a person can see, with only the items they may use.
export function visibleGroups(hasPermission) {
  return NAV_GROUPS.map((group) => ({
    ...group,
    items: group.items.filter((item) => !item.permission || hasPermission(item.permission))
  })).filter((group) => group.items.length > 0);
}
