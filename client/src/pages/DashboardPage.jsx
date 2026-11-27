import { useEffect, useState } from "react";
import { getHealth } from "../api/index.js";
import { useAuth } from "../auth/AuthContext.jsx";
import { formatRole } from "../format.js";
import { PERMISSION_LABELS } from "../permissionLabels.js";

const STATUS_TEXT = {
  checking: "Checking the server.",
  ok: "The server is running.",
  down: "The server is not responding. Start the API, then refresh this page."
};

export default function DashboardPage() {
  const { user } = useAuth();
  const [serverState, setServerState] = useState("checking");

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

  const firstName = user.fullName.split(" ")[0];

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Welcome, {firstName}</h1>
        <p>You are signed in as {user.roles.map(formatRole).join(", ")}.</p>
      </header>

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
