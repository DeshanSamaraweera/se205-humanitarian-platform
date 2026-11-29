import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { getActiveRequests, getHealth, getMetrics, getMyRequests, getReviewQueue } from "../api/index.js";
import { useAuth } from "../auth/AuthContext.jsx";
import { formatMinutes, formatRole } from "../format.js";
import { higherUrgency } from "../labels.js";
import { visibleGroups } from "../navigation.js";
import { PERMISSION_LABELS } from "../permissionLabels.js";

const FINISHED = ["Closed", "Rejected", "MergedDuplicate"];

// Loads a figure for the dashboard. If it fails the figure just stays blank: the page never breaks over a number.
function useQuiet(enabled, load) {
  const [data, setData] = useState(null);
  useEffect(() => {
    if (!enabled) return undefined;
    let cancelled = false;
    load()
      .then((value) => {
        if (!cancelled) setData(value);
      })
      .catch(() => {
        if (!cancelled) setData(null);
      });
    return () => {
      cancelled = true;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [enabled]);
  return data;
}

function Stat({ label, value, hint, to }) {
  return (
    <div className="stat">
      <dt>{label}</dt>
      <dd>{value ?? "..."}</dd>
      {hint && <p className="field-hint">{hint}</p>}
      {to && (
        <p>
          <Link to={to}>Open</Link>
        </p>
      )}
    </div>
  );
}

export default function DashboardPage() {
  const { user, hasPermission } = useAuth();
  const canCreate = hasPermission("requests.create");
  const canReview = hasPermission("requests.review");
  const canAllocate = hasPermission("resources.allocate");
  const canReport = hasPermission("reports.view");

  const [serverState, setServerState] = useState("checking");
  useEffect(() => {
    let cancelled = false;
    getHealth()
      .then(() => !cancelled && setServerState("ok"))
      .catch(() => !cancelled && setServerState("down"));
    return () => {
      cancelled = true;
    };
  }, []);

  const mine = useQuiet(canCreate, getMyRequests);
  const queue = useQuiet(canReview, getReviewQueue);
  const active = useQuiet(canAllocate, getActiveRequests);
  const metrics = useQuiet(canReport, getMetrics);

  const firstName = user.fullName.split(" ")[0];
  const open = mine ? mine.filter((item) => !FINISHED.includes(item.status)).length : null;
  const critical = queue
    ? queue.filter((item) => higherUrgency(item.suggestedUrgency, item.declaredUrgency) === "Critical").length
    : 0;

  const showToday = canReview || canAllocate || canReport;
  const links = visibleGroups(hasPermission)
    .flatMap((group) => group.items)
    .filter((item) => item.hint && item.to !== "/help/new");

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Welcome, {firstName}</h1>
        <p className="role-chips">
          {user.roles.map((role) => (
            <span key={role} className="chip" data-tone="info">
              {formatRole(role)}
            </span>
          ))}
          <span className="status-line" role="status">
            <span className="status-dot" data-state={serverState} aria-hidden="true" />
            {serverState === "ok" && "Server running"}
            {serverState === "checking" && "Checking the server"}
            {serverState === "down" && "Server not responding. Start the API, then refresh this page."}
          </span>
        </p>
      </header>

      {canCreate && (
        <section className="hero stack" aria-labelledby="need-help">
          <h2 id="need-help">Need help?</h2>
          <p>
            Tell us what is needed and follow what happens next.
            {open !== null && open > 0 ? ` You have ${open} open ${open === 1 ? "request" : "requests"}.` : ""}
          </p>
          <div className="button-row">
            <Link className="button" to="/help/new">
              Ask for help
            </Link>
            <Link className="button" to="/requests">
              My requests
            </Link>
          </div>
        </section>
      )}

      {showToday && (
        <section className="stack" aria-labelledby="today">
          <h2 id="today">Today</h2>
          <dl className="stats">
            {canReview && (
              <Stat
                label="Waiting for review"
                value={queue ? queue.length : null}
                hint={queue ? (critical > 0 ? `${critical} critical` : "None critical") : undefined}
                to="/review"
              />
            )}
            {canAllocate && <Stat label="Active work" value={active ? active.length : null} hint="Need stock, dispatch or delivery" to="/work" />}
            {canReport && (
              <>
                <Stat label="Unresolved cases" value={metrics ? metrics.cases.unresolved : null}
                  hint={metrics ? `of ${metrics.cases.total} requests` : undefined} to="/reports" />
                <Stat label="Average response" value={metrics ? formatMinutes(metrics.response.averageMinutes) : null}
                  hint="Request to first decision" />
                <Stat label="AI override rate"
                  value={metrics ? (metrics.ai.overrideRatePercent == null ? "No data yet" : `${metrics.ai.overrideRatePercent}%`) : null}
                  hint="Suggestions a person changed or declined" />
              </>
            )}
          </dl>
        </section>
      )}

      <section className="stack" aria-labelledby="go-to">
        <h2 id="go-to">Go to</h2>
        <ul className="dash-grid plain-grid">
          {links.map((item) => (
            <li key={item.to}>
              <Link className="card-link" to={item.to}>
                <strong>{item.label}</strong>
                <span>{item.hint}</span>
              </Link>
            </li>
          ))}
        </ul>
      </section>

      <details className="permissions">
        <summary>What your account can do</summary>
        <ul className="plain-list">
          {user.permissions.map((permission) => (
            <li key={permission}>{PERMISSION_LABELS[permission] ?? permission}</li>
          ))}
        </ul>
      </details>
    </div>
  );
}
