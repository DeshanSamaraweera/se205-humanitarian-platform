import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { getMyNotifications } from "../api/index.js";
import { formatDateTime } from "../format.js";

export default function MessagesPage() {
  const [state, setState] = useState({ status: "loading", items: [], error: null });

  useEffect(() => {
    let cancelled = false;
    getMyNotifications()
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
        <h1>Messages</h1>
        <p>Updates about your requests, newest first.</p>
      </header>

      {state.status === "loading" && <p role="status">Loading your messages.</p>}

      {state.status === "error" && (
        <p className="notice notice-error" role="alert">
          {state.error}
        </p>
      )}

      {state.status === "ready" && state.items.length === 0 && <p role="status">You have no messages yet.</p>}

      {state.items.length > 0 && (
        <ul className="messages plain-list">
          {state.items.map((item) => (
            <li key={item.id} className="panel stack">
              <h2>{item.subject}</h2>
              <p>{item.body}</p>
              <p className="field-hint">
                <time dateTime={item.createdAtUtc}>{formatDateTime(item.createdAtUtc)}</time>
                {item.requestId && (
                  <>
                    {" "}
                    · <Link to={`/requests/${item.requestId}`}>View the request</Link>
                  </>
                )}
              </p>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
