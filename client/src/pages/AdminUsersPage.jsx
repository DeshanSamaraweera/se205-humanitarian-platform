import { useCallback, useEffect, useState } from "react";
import { changeUserRole, createAdminUser, getAdminRoles, getAdminUsers, getOrganisations, setUserActive } from "../api/index.js";
import { useAuth } from "../auth/AuthContext.jsx";
import FormField from "../components/FormField.jsx";
import { formatRole } from "../format.js";
import { PERMISSION_LABELS } from "../permissionLabels.js";

const EMPTY = { email: "", fullName: "", password: "", role: "CaseManager", organisationId: "" };

export default function AdminUsersPage() {
  const { user: me } = useAuth();
  const [users, setUsers] = useState([]);
  const [roles, setRoles] = useState([]);
  const [organisations, setOrganisations] = useState([]);
  const [loadError, setLoadError] = useState(null);
  const [form, setForm] = useState(EMPTY);
  const [fieldErrors, setFieldErrors] = useState({});
  const [pendingRole, setPendingRole] = useState({});
  const [message, setMessage] = useState("");
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    try {
      const [u, r, o] = await Promise.all([getAdminUsers(), getAdminRoles(), getOrganisations()]);
      setUsers(u);
      setRoles(r);
      setOrganisations(o);
      setLoadError(null);
    } catch (err) {
      setLoadError(err.message);
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  const update = (field) => (event) => setForm({ ...form, [field]: event.target.value });
  const firstError = (field) => (fieldErrors[field] ? fieldErrors[field].join(" ") : undefined);

  async function act(action, success) {
    setError(null);
    setMessage("");
    try {
      await action();
      setMessage(success);
      await load();
    } catch (err) {
      setError(err.message);
    }
  }

  async function create(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setFieldErrors({});
    setMessage("");
    try {
      await createAdminUser({ ...form, organisationId: form.organisationId || null });
      setMessage("Account created. Share the password with the person securely and ask them to keep it private.");
      setForm(EMPTY);
      await load();
    } catch (err) {
      setFieldErrors(err.errors || {});
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  const permissionKeys = Object.keys(PERMISSION_LABELS);

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Users and roles</h1>
        <p>
          Create staff accounts, change roles and switch accounts off. People who register themselves are always
          affected persons. A role change applies the next time the person signs in.
        </p>
      </header>

      {loadError && (
        <p className="notice notice-error" role="alert">
          {loadError}
        </p>
      )}
      {message && <p role="status">{message}</p>}
      {error && !Object.keys(fieldErrors).length && (
        <p className="notice notice-error" role="alert">
          {error}
        </p>
      )}

      {users.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>Accounts</caption>
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Email</th>
                <th scope="col">Organisation</th>
                <th scope="col">Role</th>
                <th scope="col">Status</th>
                <th scope="col">Actions</th>
              </tr>
            </thead>
            <tbody>
              {users.map((u) => {
                const isMe = me && u.id === me.id;
                const chosen = pendingRole[u.id] ?? u.roles[0] ?? "";
                return (
                  <tr key={u.id}>
                    <th scope="row">{u.fullName}</th>
                    <td>{u.email}</td>
                    <td>{u.organisationName ?? "None"}</td>
                    <td>
                      <label className="visually-hidden" htmlFor={`role-${u.id}`}>
                        Role for {u.fullName}
                      </label>
                      <select id={`role-${u.id}`} value={chosen} disabled={isMe}
                        onChange={(e) => setPendingRole({ ...pendingRole, [u.id]: e.target.value })}>
                        {roles.map((r) => (
                          <option key={r.name} value={r.name}>
                            {formatRole(r.name)}
                          </option>
                        ))}
                      </select>
                    </td>
                    <td>{u.isActive ? "Active" : "Switched off"}</td>
                    <td>
                      <div className="button-row">
                        <button type="button" className="button button-quiet" disabled={isMe || chosen === u.roles[0]}
                          onClick={() => act(() => changeUserRole(u.id, chosen), `Role changed for ${u.fullName}.`)}>
                          Change role<span className="visually-hidden"> for {u.fullName}</span>
                        </button>
                        <button type="button" className="button button-quiet" disabled={isMe && u.isActive}
                          onClick={() =>
                            act(() => setUserActive(u.id, !u.isActive), u.isActive ? `${u.fullName} switched off.` : `${u.fullName} switched back on.`)
                          }>
                          {u.isActive ? "Switch off" : "Switch on"}
                          <span className="visually-hidden"> {u.fullName}</span>
                        </button>
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}

      <form className="stack form-narrow" onSubmit={create}>
        <h2>Create a staff account</h2>
        <FormField id="email" label="Email" type="email" required value={form.email} onChange={update("email")}
          error={firstError("email")} />
        <FormField id="fullName" label="Full name" required maxLength={200} value={form.fullName}
          onChange={update("fullName")} error={firstError("fullname")} />
        <FormField id="password" label="Temporary password" type="password" required autoComplete="new-password"
          value={form.password} onChange={update("password")} error={firstError("password")}
          hint="At least 8 characters with an uppercase letter, a lowercase letter and a digit." />

        <div className="field">
          <label htmlFor="role">Role</label>
          <select id="role" value={form.role} onChange={update("role")}>
            {roles.map((r) => (
              <option key={r.name} value={r.name}>
                {formatRole(r.name)}
              </option>
            ))}
          </select>
          {firstError("role") && <p className="field-error">{firstError("role")}</p>}
        </div>

        <div className="field">
          <label htmlFor="organisationId">Organisation (optional)</label>
          <select id="organisationId" value={form.organisationId} onChange={update("organisationId")}>
            <option value="">None</option>
            {organisations.map((o) => (
              <option key={o.id} value={o.id}>
                {o.name}
              </option>
            ))}
          </select>
        </div>

        <button type="submit" className="button" disabled={busy}>
          {busy ? "Creating" : "Create account"}
        </button>
      </form>

      {roles.length > 0 && (
        <section className="stack" aria-labelledby="matrix-title">
          <h2 id="matrix-title">What each role can do</h2>
          <div className="table-wrap">
            <table>
              <caption>Permissions by role. The server enforces exactly this table.</caption>
              <thead>
                <tr>
                  <th scope="col">Permission</th>
                  {roles.map((r) => (
                    <th key={r.name} scope="col">
                      {formatRole(r.name)}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {permissionKeys.map((key) => (
                  <tr key={key}>
                    <th scope="row">{PERMISSION_LABELS[key]}</th>
                    {roles.map((r) => (
                      <td key={r.name}>
                        {r.permissions.includes(key) ? "Yes" : <span aria-label="No">-</span>}
                      </td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      )}
    </div>
  );
}
