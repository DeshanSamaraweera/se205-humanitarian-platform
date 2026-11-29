import { useState } from "react";
import { Link, Navigate, useLocation } from "react-router-dom";
import { useAuth } from "../auth/AuthContext.jsx";
import FormField from "../components/FormField.jsx";
import { DEMO_ACCOUNTS, DEMO_PASSWORD } from "../demoAccounts.js";

export default function LoginPage() {
  const { user, login, notice } = useAuth();
  const location = useLocation();
  const [email, setEmail] = useState(location.state?.registeredEmail ?? "");
  const [password, setPassword] = useState("");
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  if (user) return <Navigate to={location.state?.from?.pathname ?? "/"} replace />;

  async function handleSubmit(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await login(email, password);
    } catch (err) {
      setError(err.message || "Something went wrong. Try again.");
    } finally {
      setBusy(false);
    }
  }

  function fillDemoAccount(event) {
    if (!event.target.value) return;
    setEmail(event.target.value);
    setPassword(DEMO_PASSWORD);
  }

  return (
    <div className="auth-page">
      <section className="auth-intro">
        <p className="brand-large">Aid Coordination</p>
        <p>Requests for help, relief stock, shelters and volunteers in one place.</p>
        <ul className="auth-points">
          <li>Ask for help and follow every step</li>
          <li>Coordinators decide, with the reasons shown</li>
          <li>Everything that happens is recorded</li>
        </ul>
      </section>

      <section className="auth-panel">
        <h1>Sign in</h1>
        {location.state?.registeredEmail && (
          <p className="notice notice-ok" role="status">
            Account created. Sign in to continue.
          </p>
        )}
        {notice && (
          <p className="notice" role="status">
            {notice}
          </p>
        )}
        {error && (
          <p className="notice notice-error" role="alert">
            {error}
          </p>
        )}

        <form className="stack" onSubmit={handleSubmit}>
          <FormField
            id="email"
            label="Email"
            type="email"
            autoComplete="username"
            required
            value={email}
            onChange={(event) => setEmail(event.target.value)}
          />
          <FormField
            id="password"
            label="Password"
            type="password"
            autoComplete="current-password"
            required
            value={password}
            onChange={(event) => setPassword(event.target.value)}
          />
          <button type="submit" className="button" disabled={busy}>
            {busy ? "Signing in" : "Sign in"}
          </button>
        </form>

        <p className="auth-alt">
          Affected by a crisis? <Link to="/register">Create an account to ask for help</Link>.
        </p>

        {import.meta.env.DEV && (
          <div className="demo">
            <label htmlFor="demo-account">Fill in a demo account (development only)</label>
            <select id="demo-account" defaultValue="" onChange={fillDemoAccount}>
              <option value="">Choose a role</option>
              {DEMO_ACCOUNTS.map((account) => (
                <option key={account.email} value={account.email}>
                  {account.label}
                </option>
              ))}
            </select>
          </div>
        )}
      </section>
    </div>
  );
}
