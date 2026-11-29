// Where a request is on its way, as five steps. Words and a tick mark carry the meaning; colour only adds to it.
const STEPS = ["Received", "In review", "Approved", "On the way", "Delivered"];

// Which step each status has reached. Fulfilled and Closed mean the last step is done.
const REACHED = {
  Submitted: 0,
  AwaitingReview: 1,
  Approved: 2,
  Assigned: 3,
  InProgress: 3,
  Fulfilled: 4,
  Closed: 4
};

export default function StatusTrack({ status }) {
  const reached = REACHED[status];
  if (reached === undefined) return null; // Rejected or combined: the status chip and the history say enough

  const finished = reached === STEPS.length - 1;

  return (
    <ol className="track" aria-label="Progress of this request">
      {STEPS.map((label, index) => {
        const state = index < reached || finished ? "done" : index === reached ? "current" : "next";
        return (
          <li key={label} data-state={state} aria-current={state === "current" ? "step" : undefined}>
            <span>
              <span className="visually-hidden">{state === "done" ? "Done: " : state === "current" ? "Now: " : "Next: "}</span>
              {label}
            </span>
          </li>
        );
      })}
    </ol>
  );
}
