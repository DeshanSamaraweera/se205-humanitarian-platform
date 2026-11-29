import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { getHealth, getReviewQueue } from "../api/index.js";
import { useAuth } from "../auth/AuthContext.jsx";
import { formatRole } from "../format.js";
import { higherUrgency } from "../labels.js";
import { PERMISSION_LABELS } from "../permissionLabels.js";

const STATUS_TEXT = {
  checking: "Checking the server.",
  ok: "The server is running.",
  down: "The server is not responding. Start the API, then refresh this page."
};

export default function DashboardPage() {
  const { user, hasPermission } = useAuth();
  const canReview = hasPermission("requests.review");
  const [serverState, setServerState] = useState("checking");
  const [queue, setQueue] = useState(null);

  useEffect(() => {
    let cancelled = false;
    getHealth()
      .then(() => {
        if (!cancelled) setServerState("ok");
      })
      .catch(() => {
        if (!cancelled) setServerState("down");
      });
    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    if (!canReview) return undefined;
    let cancelled = false;
    getReviewQueue()
      .then((items) => {
        if (!cancelled) setQueue(items);
      })
      .catch(() => {
        if (!cancelled) setQueue(null);
      });
    return () => {
      cancelled = true;
    };
  }, [canReview]);

  const firstName = user.fullName.split(" ")[0];
  const critical = queue ? queue.filter((item) => higherUrgency(item.suggestedUrgency, item.declaredUrgency) === "Critical").length : 0;

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Welcome, {firstName}</h1>
        <p>You are signed in as {user.roles.map(formatRole).join(", ")}.</p>
      </header>

      {hasPermission("requests.create") && (
        <section className="stack" aria-labelledby="need-help">
          <h2 id="need-help">Need help?</h2>
          <p>Tell us what is needed and follow what happens next.</p>
          <div className="button-row">
            <Link className="button" to="/help/new">
              Ask for help
            </Link>
            <Link className="button button-quiet" to="/requests">
              My requests
            </Link>
          </div>
        </section>
      )}

      {canReview && (
        <section className="stack" aria-labelledby="waiting">
          <h2 id="waiting">Waiting for review</h2>
          {queue === null ? (
            <p role="status">Checking the queue.</p>
          ) : (
            <p className="summary" role="status">
              {queue.length === 0
                ? "Nothing is waiting."
                : `${queue.length} waiting${critical > 0 ? `, ${critical} critical` : ""}.`}
            </p>
          )}
          <p>
            <Link className="button" to="/review">
              Open the review queue
            </Link>
          </p>
        </section>
      )}

      {hasPermission("resources.allocate") && (
        <section className="stack" aria-labelledby="active-work">
          <h2 id="active-work">Active work</h2>
          <p>Approved requests that need stock, a shelter place, dispatch or delivery.</p>
          <p>
            <Link className="button" to="/work">
              Open the work list
            </Link>
          </p>
        </section>
      )}

      {hasPermission("reports.view") && (
        <section className="stack" aria-labelledby="reports-link">
          <h2 id="reports-link">Reports</h2>
          <p>Unresolved cases, response time, stock use, shelter occupancy and how often people override the AI.</p>
          <p>
            <Link className="button" to="/reports">
              Open the reports
            </Link>
          </p>
        </section>
      )}

      <section className="stack" aria-labelledby="messages-link">
        <h2 id="messages-link">Messages</h2>
        <p>
          <Link to="/messages">See your messages</Link>
        </p>
      </section>

      <section className="stack" aria-labelledby="can-do">
        <h2 id="can-do">What you can do</h2>
        <ul className="plain-list">
          {user.permissions.map((permission) => (
            <li key={permission}>{PERMISSION_LABELS[permission] ?? permission}</li>
          ))}
        </ul>
      </section>

      <section className="stack" aria-labelledby="server-status">
        <h2 id="server-status">Server status</h2>
        <p role="status">{STATUS_TEXT[serverState]}</p>
      </section>
    </div>
  );
}
