import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { getActiveRequests } from "../api/index.js";
import UrgencyBadge from "../components/UrgencyBadge.jsx";
import { formatAge, snippet } from "../format.js";
import StatusChip from "../components/StatusChip.jsx";
import { CATEGORY_LABELS, REQUEST_STATUS_TONE, STATUS_LABELS } from "../labels.js";

const NEXT_STEP = {
  Approved: "Allocate",
  Assigned: "Dispatch",
  InProgress: "Deliver",
  Fulfilled: "Close"
};

export default function ActiveRequestsPage() {
  const [state, setState] = useState({ status: "loading", items: [], error: null });
  const [reloads, setReloads] = useState(0);

  useEffect(() => {
    let cancelled = false;
    getActiveRequests()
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

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Active work</h1>
        <p>Approved requests that still need stock, dispatch, delivery or closing. Most urgent first.</p>
      </header>

      {state.status === "loading" && <p role="status">Loading the list.</p>}

      {state.status === "error" && (
        <p className="notice notice-error" role="alert">
          {state.error}
        </p>
      )}

      {state.status === "ready" && state.items.length === 0 && <p role="status">Nothing is waiting for action.</p>}

      {state.items.length > 0 && (
        <>
          <p>
            <button type="button" className="button button-quiet" onClick={() => setReloads(reloads + 1)}>
              Refresh
            </button>
          </p>
          <div className="table-wrap">
            <table>
              <caption>Requests being fulfilled</caption>
              <thead>
                <tr>
                  <th scope="col">Urgency</th>
                  <th scope="col">Need</th>
                  <th scope="col">Request</th>
                  <th scope="col">People</th>
                  <th scope="col">Status</th>
                  <th scope="col">Waiting</th>
                  <th scope="col">Next step</th>
                </tr>
              </thead>
              <tbody>
                {state.items.map((item) => (
                  <tr key={item.id}>
                    <td>
                      <UrgencyBadge level={item.urgency} />
                    </td>
                    <td>{CATEGORY_LABELS[item.category] ?? item.category}</td>
                    <td>{snippet(item.description, 100)}</td>
                    <td>{item.peopleAffected}</td>
                    <td>
                      <StatusChip tone={REQUEST_STATUS_TONE[item.status]}>{STATUS_LABELS[item.status] ?? item.status}</StatusChip>
                    </td>
                    <td>{formatAge(item.createdAtUtc)}</td>
                    <td>
                      <Link to={`/requests/${item.id}`}>{NEXT_STEP[item.status] ?? "Open"}</Link>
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
