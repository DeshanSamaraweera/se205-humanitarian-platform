import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { getMyRequests } from "../api/index.js";
import UrgencyBadge from "../components/UrgencyBadge.jsx";
import { formatDateTime, snippet } from "../format.js";
import StatusChip from "../components/StatusChip.jsx";
import { CATEGORY_LABELS, REQUEST_STATUS_TONE, STATUS_LABELS } from "../labels.js";

export default function MyRequestsPage() {
  const [state, setState] = useState({ status: "loading", items: [], error: null });

  useEffect(() => {
    let cancelled = false;
    getMyRequests()
      .then((items) => {
        if (!cancelled) setState({ status: "ready", items, error: null });
      })
      .catch((error) => {
        if (!cancelled) setState({ status: "error", items: [], error: error.message });
      });
    return () => {
      cancelled = true;
    };
  }, []);

  return (
    <div className="stack">
      <header className="page-header">
        <h1>My requests</h1>
        <p>Everything you have asked for, newest first.</p>
      </header>

      {state.status === "loading" && <p role="status">Loading your requests.</p>}

      {state.status === "error" && (
        <p className="notice notice-error" role="alert">
          {state.error}
        </p>
      )}

      {state.status === "ready" && state.items.length === 0 && (
        <p>
          You haven't asked for help yet. <Link to="/help/new">Ask for help</Link>.
        </p>
      )}

      {state.status === "ready" && state.items.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>{state.items.length} requests</caption>
            <thead>
              <tr>
                <th scope="col">Sent</th>
                <th scope="col">Need</th>
                <th scope="col">Urgency</th>
                <th scope="col">Status</th>
                <th scope="col">Details</th>
              </tr>
            </thead>
            <tbody>
              {state.items.map((item) => (
                <tr key={item.id}>
                  <td>{formatDateTime(item.createdAtUtc)}</td>
                  <td>
                    {CATEGORY_LABELS[item.category] ?? item.category}
                    <br />
                    <span className="field-hint">{snippet(item.description, 70)}</span>
                  </td>
                  <td>
                    <UrgencyBadge level={item.urgency} />
                  </td>
                  <td>
                    <StatusChip tone={REQUEST_STATUS_TONE[item.status]}>{STATUS_LABELS[item.status] ?? item.status}</StatusChip>
                  </td>
                  <td>
                    <Link to={`/requests/${item.id}`}>View</Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
