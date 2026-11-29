import { useCallback, useEffect, useState } from "react";
import { createOrganisation, getOrganisations } from "../api/index.js";
import FormField from "../components/FormField.jsx";
import { ORGANISATION_TYPES } from "../labels.js";

const EMPTY = { name: "", type: "Ngo", countryCode: "" };

export default function OrganisationsPage() {
  const [items, setItems] = useState([]);
  const [loadError, setLoadError] = useState(null);
  const [form, setForm] = useState(EMPTY);
  const [fieldErrors, setFieldErrors] = useState({});
  const [message, setMessage] = useState("");
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    try {
      setItems(await getOrganisations());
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

  async function create(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setFieldErrors({});
    setMessage("");
    try {
      await createOrganisation(form);
      setMessage("Organisation added.");
      setForm(EMPTY);
      await load();
    } catch (err) {
      setFieldErrors(err.errors || {});
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Organisations</h1>
        <p>The agencies and partners that staff accounts, stock and shelters belong to.</p>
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

      {items.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>Organisations</caption>
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Type</th>
                <th scope="col">Country</th>
                <th scope="col">Status</th>
              </tr>
            </thead>
            <tbody>
              {items.map((o) => (
                <tr key={o.id}>
                  <th scope="row">{o.name}</th>
                  <td>{o.type}</td>
                  <td>{o.countryCode}</td>
                  <td>{o.isActive ? "Active" : "Inactive"}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <form className="stack form-narrow" onSubmit={create}>
        <h2>Add an organisation</h2>
        <FormField id="orgName" label="Name" required maxLength={200} value={form.name} onChange={update("name")}
          error={firstError("name")} />
        <div className="field">
          <label htmlFor="orgType">Type</label>
          <select id="orgType" value={form.type} onChange={update("type")}>
            {ORGANISATION_TYPES.map((t) => (
              <option key={t} value={t}>
                {t}
              </option>
            ))}
          </select>
        </div>
        <FormField id="countryCode" label="Country code" required maxLength={2} value={form.countryCode}
          onChange={update("countryCode")} error={firstError("countrycode")} hint="Two letters, for example LK." />
        <button type="submit" className="button" disabled={busy}>
          {busy ? "Saving" : "Add organisation"}
        </button>
      </form>
    </div>
  );
}
