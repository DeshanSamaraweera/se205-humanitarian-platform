import { useEffect, useState } from "react";
import { getAuditEvents } from "../api/index.js";
import { formatDateTime, prettyJson, shortId } from "../format.js";

const TAKE_OPTIONS = [25, 50, 100, 200];

export default function AuditPage() {
  const [draft, setDraft] = useState({ entityType: "", entityId: "", take: 50 });
  const [filters, setFilters] = useState(draft);
  const [reloads, setReloads] = useState(0);
  const [state, setState] = useState({ status: "loading", events: [], error: null });

  useEffect(() => {
    let cancelled = false;
    setState((previous) => ({ ...previous, status: "loading", error: null }));
    getAuditEvents(filters)
      .then((events) => {
        if (!cancelled) setState({ status: "ready", events, error: null });
      })
      .catch((error) => {
        if (!cancelled) setState({ status: "error", events: [], error: error.message });
      });
    return () => {
      cancelled = true;
    };
  }, [filters, reloads]);

  const updateDraft = (field) => (event) => setDraft({ ...draft, [field]: event.target.value });

  function applyFilters(event) {
    event.preventDefault();
    setFilters({ ...draft, take: Number(draft.take) });
  }

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Audit log</h1>
        <p>Every sign-in and change is recorded here, newest first.</p>
      </header>

      <form className="filters" onSubmit={applyFilters}>
        <div className="field">
          <label htmlFor="entityType">Type of record</label>
          <input id="entityType" value={draft.entityType} onChange={updateDraft("entityType")} placeholder="For example User" />
        </div>
        <div className="field">
          <label htmlFor="entityId">Record ID</label>
          <input id="entityId" value={draft.entityId} onChange={updateDraft("entityId")} />
        </div>
        <div className="field">
          <label htmlFor="take">Show</label>
          <select id="take" value={draft.take} onChange={updateDraft("take")}>
            {TAKE_OPTIONS.map((option) => (
              <option key={option} value={option}>
                {option} events
              </option>
            ))}
          </select>
        </div>
        <button type="submit" className="button">
          Apply filters
        </button>
        <button type="button" className="button button-quiet" onClick={() => setReloads(reloads + 1)}>
          Refresh
        </button>
      </form>

      {state.status === "loading" && <p role="status">Loading audit events.</p>}

      {state.status === "error" && (
        <p className="notice notice-error" role="alert">
          {state.error}
        </p>
      )}

      {state.status === "ready" && state.events.length === 0 && (
        <p role="status">No audit events match these filters. Clear the filters to see everything.</p>
      )}

      {state.status === "ready" && state.events.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>{state.events.length} audit events, newest first</caption>
            <thead>
              <tr>
                <th scope="col">Time</th>
                <th scope="col">Action</th>
                <th scope="col">Record</th>
                <th scope="col">User</th>
                <th scope="col">IP address</th>
                <th scope="col">Details</th>
              </tr>
            </thead>
            <tbody>
              {state.events.map((event) => (
                <tr key={event.id}>
                  <td>
                    <time dateTime={event.occurredAtUtc}>{formatDateTime(event.occurredAtUtc)}</time>
                  </td>
                  <td>{event.action}</td>
                  <td>
                    {event.entityType} <span title={event.entityId}>{shortId(event.entityId)}</span>
                  </td>
                  <td>{event.userId ? <span title={event.userId}>{shortId(event.userId)}</span> : "Not signed in"}</td>
                  <td>{event.ipAddress || "Unknown"}</td>
                  <td>
                    {event.detailsJson ? (
                      <details>
                        <summary>Show</summary>
                        <pre>{prettyJson(event.detailsJson)}</pre>
                      </details>
                    ) : (
                      "None"
                    )}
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
