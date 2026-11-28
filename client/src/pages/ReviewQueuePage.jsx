import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { getReviewQueue } from "../api/index.js";
import UrgencyBadge from "../components/UrgencyBadge.jsx";
import { formatAge, percent, snippet } from "../format.js";
import { CATEGORY_LABELS, higherUrgency } from "../labels.js";

export default function ReviewQueuePage() {
  const [state, setState] = useState({ status: "loading", items: [], error: null });
  const [reloads, setReloads] = useState(0);

  useEffect(() => {
    let cancelled = false;
    getReviewQueue()
      .then((items) => {
        if (!cancelled) setState({ status: "ready", items, error: null });
      })
      .catch((error) => {
        if (!cancelled) setState((previous) => ({ status: "error", items: previous.items, error: error.message }));
      });
    return () => {
      cancelled = true;
    };
  }, [reloads]);

  // The queue changes while people work, so look again every 15 seconds.
  useEffect(() => {
    const timer = setInterval(() => setReloads((count) => count + 1), 15000);
    return () => clearInterval(timer);
  }, []);

  const rows = state.items.map((item) => ({ ...item, level: higherUrgency(item.suggestedUrgency, item.declaredUrgency) }));
  const criticalCount = rows.filter((row) => row.level === "Critical").length;

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Review queue</h1>
        <p>Requests waiting for a decision, most urgent first.</p>
      </header>

      {state.status === "loading" && <p role="status">Loading the queue.</p>}

      {state.status === "error" && (
        <p className="notice notice-error" role="alert">
          {state.error}
        </p>
      )}

      {state.status !== "loading" && rows.length === 0 && state.status !== "error" && (
        <p role="status">Nothing is waiting for review.</p>
      )}

      {rows.length > 0 && (
        <>
          <p className="summary" role="status">
            {rows.length} waiting{criticalCount > 0 ? `, ${criticalCount} critical` : ""}.{" "}
            <button type="button" className="button button-quiet" onClick={() => setReloads(reloads + 1)}>
              Refresh
            </button>
          </p>
          <div className="table-wrap">
            <table>
              <caption>Requests waiting for review</caption>
              <thead>
                <tr>
                  <th scope="col">Urgency</th>
                  <th scope="col">Need</th>
                  <th scope="col">Request</th>
                  <th scope="col">People</th>
                  <th scope="col">Waiting</th>
                  <th scope="col">Assessment</th>
                  <th scope="col">Review</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((row) => (
                  <tr key={row.requestId}>
                    <td>
                      <UrgencyBadge level={row.level} />
                    </td>
                    <td>
                      {CATEGORY_LABELS[row.suggestedCategory] ?? row.suggestedCategory}
                      {row.suggestedCategory !== row.declaredCategory && (
                        <>
                          <br />
                          <span className="field-hint">asked for {CATEGORY_LABELS[row.declaredCategory] ?? row.declaredCategory}</span>
                        </>
                      )}
                    </td>
                    <td>{snippet(row.description, 110)}</td>
                    <td>{row.peopleAffected}</td>
                    <td>{formatAge(row.createdAtUtc)}</td>
                    <td>
                      {percent(row.confidence)}
                      {row.isFallback && <span className="field-hint"> (rules)</span>}
                      {row.duplicateCount > 0 && (
                        <>
                          <br />
                          <span className="field-hint">possible duplicate</span>
                        </>
                      )}
                    </td>
                    <td>
                      <Link to={`/requests/${row.requestId}`}>Review</Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </div>
  );
}
