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

export const SKILLS = ["FirstAid", "Driving", "Cooking", "Translation", "Logistics", "Counselling", "Construction"];

export const SKILL_LABELS = {
  FirstAid: "First aid",
  Driving: "Driving",
  Cooking: "Cooking",
  Translation: "Translation",
  Logistics: "Logistics",
  Counselling: "Counselling",
  Construction: "Construction"
};

export const DAYS = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

export const TASK_STATUS_LABELS = {
  Open: "Open",
  Assigned: "Waiting for an answer",
  Accepted: "Accepted",
  Completed: "Completed",
  Cancelled: "Cancelled"
};

export const DONATION_CATEGORIES = ["General", "Food", "Water", "Medicine", "Shelter", "Logistics"];

export const DONATION_STATUS_LABELS = {
  Recorded: "Recorded",
  FlaggedForReview: "Needs review",
  Cleared: "Cleared",
  Rejected: "Rejected"
};

export const CRISIS_TYPES = ["Flood", "Landslide", "Earthquake", "Storm", "DiseaseOutbreak", "Displacement", "Other"];

export const CRISIS_TYPE_LABELS = {
  Flood: "Flood",
  Landslide: "Landslide",
  Earthquake: "Earthquake",
  Storm: "Storm",
  DiseaseOutbreak: "Disease outbreak",
  Displacement: "Displacement",
  Other: "Other"
};

export const CRISIS_STATUS_LABELS = {
  Planned: "Planned",
  Active: "Active",
  Stabilising: "Stabilising",
  Closed: "Closed"
};

export const ORGANISATION_TYPES = ["Government", "Ngo", "Donor", "Medical", "Logistics", "Other"];

// Colour tone for a status chip. The words are always shown too.
export const REQUEST_STATUS_TONE = {
  Submitted: "neutral",
  AwaitingReview: "warn",
  Approved: "info",
  Assigned: "info",
  InProgress: "info",
  Fulfilled: "ok",
  Closed: "neutral",
  Rejected: "danger",
  MergedDuplicate: "neutral"
};

export const TASK_STATUS_TONE = {
  Open: "neutral",
  Assigned: "warn",
  Accepted: "info",
  Completed: "ok",
  Cancelled: "neutral"
};

export const DONATION_STATUS_TONE = {
  Recorded: "neutral",
  FlaggedForReview: "warn",
  Cleared: "ok",
  Rejected: "danger"
};
