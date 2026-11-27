import { useState } from "react";
import { Link, Navigate, useNavigate } from "react-router-dom";
import * as api from "../api/index.js";
import { useAuth } from "../auth/AuthContext.jsx";
import FormField from "../components/FormField.jsx";

export default function RegisterPage() {
  const { user } = useAuth();
  const navigate = useNavigate();
  const [form, setForm] = useState({ fullName: "", email: "", phone: "", password: "" });
  const [error, setError] = useState(null);
  const [fieldErrors, setFieldErrors] = useState({});
  const [busy, setBusy] = useState(false);

  if (user) return <Navigate to="/" replace />;

  const update = (field) => (event) => setForm({ ...form, [field]: event.target.value });
  const firstError = (field) => (fieldErrors[field] ? fieldErrors[field].join(" ") : undefined);

  async function handleSubmit(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setFieldErrors({});
    try {
      await api.register(form);
      navigate("/login", { replace: true, state: { registeredEmail: form.email } });
    } catch (err) {
      setFieldErrors(err.errors || {});
      setError(err.message || "Something went wrong. Try again.");
      setBusy(false);
    }
  }

  return (
    <div className="auth-page">
      <section className="auth-intro">
        <p className="brand-large">Aid Coordination</p>
        <p>Create an account to ask for food, medicine, shelter, transport or other help, and to follow what happens next.</p>
      </section>

      <section className="auth-panel">
        <h1>Create an account</h1>
        {error && (
          <p className="notice notice-error" role="alert">
            {error}
          </p>
        )}

        <form className="stack" onSubmit={handleSubmit}>
          <FormField
            id="fullName"
            label="Full name"
            autoComplete="name"
            required
            value={form.fullName}
            onChange={update("fullName")}
            error={firstError("fullname")}
          />
          <FormField
            id="email"
            label="Email"
            type="email"
            autoComplete="username"
            required
            value={form.email}
            onChange={update("email")}
            error={firstError("email")}
          />
          <FormField
            id="phone"
            label="Phone (optional)"
            type="tel"
            autoComplete="tel"
            value={form.phone}
            onChange={update("phone")}
            error={firstError("phone")}
          />
          <FormField
            id="password"
            label="Password"
            type="password"
            autoComplete="new-password"
            required
            hint="At least 8 characters, with an uppercase letter, a lowercase letter and a digit."
            value={form.password}
            onChange={update("password")}
            error={firstError("password")}
          />
          <button type="submit" className="button" disabled={busy}>
            {busy ? "Creating account" : "Create account"}
          </button>
        </form>

        <p className="auth-alt">
          Already have an account? <Link to="/login">Sign in</Link>.
        </p>
      </section>
    </div>
  );
}
