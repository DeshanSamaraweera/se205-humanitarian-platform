export const CATEGORY_LABELS = {
  Food: "Food",
  Water: "Water",
  Medicine: "Medicine",
  Shelter: "Shelter",
  Transport: "Transport",
  Accessibility: "Disability or mobility support",
  Other: "Something else"
};

export const CATEGORIES = Object.keys(CATEGORY_LABELS);

export const URGENCIES = ["Low", "Medium", "High", "Critical"];

export const URGENCY_HELP = {
  Low: "Can wait a few days",
  Medium: "Needed within a day or two",
  High: "Needed today",
  Critical: "A life is at risk right now"
};

// The status as the person who asked for help sees it.
export const STATUS_LABELS = {
  Submitted: "Received",
  AwaitingReview: "Waiting for review",
  Approved: "Approved, help is being arranged",
  Assigned: "Help assigned",
  InProgress: "Help is on the way",
  Fulfilled: "Help delivered",
  Closed: "Closed",
  Rejected: "Not accepted",
  MergedDuplicate: "Combined with an earlier request"
};

export function higherUrgency(a, b) {
  return URGENCIES.indexOf(a) >= URGENCIES.indexOf(b) ? a : b;
}

export const ACTION_LABELS = {
  Allocate: "Confirm allocation",
  Dispatch: "Mark as dispatched",
  Deliver: "Mark as delivered",
  Close: "Close request"
};

export const FACILITIES = ["Medical", "Water", "Power", "WheelchairAccess", "Kitchen", "Sanitation"];

export const FACILITY_LABELS = {
  Medical: "Medical care",
  Water: "Clean water",
  Power: "Power",
  WheelchairAccess: "Wheelchair access",
  Kitchen: "Kitchen",
  Sanitation: "Toilets and washing"
};
