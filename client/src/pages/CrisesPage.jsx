import { useCallback, useEffect, useState } from "react";
import { addCrisisArea, changeCrisisStatus, createCrisis, getCrises } from "../api/index.js";
import FormField from "../components/FormField.jsx";
import { formatDateTime } from "../format.js";
import { CRISIS_STATUS_LABELS, CRISIS_TYPES, CRISIS_TYPE_LABELS } from "../labels.js";

// The same forward steps the server allows. The server checks them again.
const NEXT_STEPS = {
  Planned: [
    ["Active", "Activate"],
    ["Closed", "Close"]
  ],
  Active: [
    ["Stabilising", "Mark as stabilising"],
    ["Closed", "Close"]
  ],
  Stabilising: [
    ["Active", "Back to active"],
    ["Closed", "Close"]
  ],
  Closed: []
};

const EMPTY_CRISIS = { name: "", type: "Flood", activate: false };
const EMPTY_AREA = { crisisId: "", name: "", centreLatitude: "", centreLongitude: "", radiusKm: "" };

export default function CrisesPage() {
  const [crises, setCrises] = useState([]);
  const [loadError, setLoadError] = useState(null);
  const [form, setForm] = useState(EMPTY_CRISIS);
  const [area, setArea] = useState(EMPTY_AREA);
  const [crisisErrors, setCrisisErrors] = useState({});
  const [areaErrors, setAreaErrors] = useState({});
  const [message, setMessage] = useState("");
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    try {
      setCrises(await getCrises());
      setLoadError(null);
    } catch (err) {
      setLoadError(err.message);
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  const open = crises.filter((c) => c.status !== "Closed");

  async function create(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setCrisisErrors({});
    setMessage("");
    try {
      await createCrisis(form);
      setMessage(form.activate ? "Crisis created and active. New help requests will attach to it." : "Crisis created as planned.");
      setForm(EMPTY_CRISIS);
      await load();
    } catch (err) {
      setCrisisErrors(err.errors || {});
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  async function move(crisis, status) {
    setError(null);
    setMessage("");
    try {
      await changeCrisisStatus(crisis.id, status);
      setMessage(`${crisis.name} is now ${CRISIS_STATUS_LABELS[status].toLowerCase()}.`);
      await load();
    } catch (err) {
      setError(err.message);
    }
  }

  async function addArea(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setAreaErrors({});
    setMessage("");
    try {
      await addCrisisArea(area.crisisId, {
        name: area.name,
        centreLatitude: Number(area.centreLatitude),
        centreLongitude: Number(area.centreLongitude),
        radiusKm: Number(area.radiusKm)
      });
      setMessage("Area added.");
      setArea({ ...EMPTY_AREA, crisisId: area.crisisId });
      await load();
    } catch (err) {
      setAreaErrors(err.errors || {});
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Crisis events</h1>
        <p>
          Set up a response, divide it into operational areas, and move it from planned to active to closed. New help
          requests attach to the most recently created active crisis.
        </p>
      </header>

      {loadError && (
        <p className="notice notice-error" role="alert">
          {loadError}
        </p>
      )}
      {message && <p role="status">{message}</p>}
      {error && !Object.keys(crisisErrors).length && !Object.keys(areaErrors).length && (
        <p className="notice notice-error" role="alert">
          {error}
        </p>
      )}

      {crises.map((crisis) => (
        <section key={crisis.id} className="panel stack" aria-labelledby={`crisis-${crisis.id}`}>
          <h2 id={`crisis-${crisis.id}`}>{crisis.name}</h2>
          <p>
            {CRISIS_TYPE_LABELS[crisis.type] ?? crisis.type}, {CRISIS_STATUS_LABELS[crisis.status] ?? crisis.status}. Created{" "}
            {formatDateTime(crisis.createdAtUtc)}
            {crisis.closedAtUtc ? `, closed ${formatDateTime(crisis.closedAtUtc)}` : ""}.
          </p>

          {crisis.areas.length > 0 ? (
            <ul className="plain-list">
              {crisis.areas.map((a) => (
                <li key={a.id}>
                  {a.name}: {a.radiusKm} km around {a.centreLatitude.toFixed(4)}, {a.centreLongitude.toFixed(4)}
                </li>
              ))}
            </ul>
          ) : (
            <p className="field-hint">No operational areas yet.</p>
          )}

          {NEXT_STEPS[crisis.status].length > 0 && (
            <div className="button-row">
              {NEXT_STEPS[crisis.status].map(([status, label]) => (
                <button key={status} type="button" className={status === "Closed" ? "button button-quiet" : "button"}
                  onClick={() => move(crisis, status)}>
                  {label}
                  <span className="visually-hidden"> {crisis.name}</span>
                </button>
              ))}
            </div>
          )}
        </section>
      ))}

      <form className="stack form-narrow" onSubmit={create}>
        <h2>Create a crisis response</h2>
        <FormField id="crisisName" label="Name" required maxLength={150} value={form.name}
          onChange={(e) => setForm({ ...form, name: e.target.value })} error={crisisErrors.name?.join(" ")} />
        <div className="field">
          <label htmlFor="crisisType">Type</label>
          <select id="crisisType" value={form.type} onChange={(e) => setForm({ ...form, type: e.target.value })}>
            {CRISIS_TYPES.map((t) => (
              <option key={t} value={t}>
                {CRISIS_TYPE_LABELS[t]}
              </option>
            ))}
          </select>
        </div>
        <label className="choice">
          <input type="checkbox" checked={form.activate} onChange={() => setForm({ ...form, activate: !form.activate })} />
          <span>Make it active now (new requests will attach to it)</span>
        </label>
        <button type="submit" className="button" disabled={busy}>
          Create crisis
        </button>
      </form>

      <form className="stack form-narrow" onSubmit={addArea}>
        <h2>Add an operational area</h2>
        <div className="field">
          <label htmlFor="areaCrisis">Crisis</label>
          <select id="areaCrisis" required value={area.crisisId} onChange={(e) => setArea({ ...area, crisisId: e.target.value })}>
            <option value="">Choose a crisis</option>
            {open.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </select>
        </div>
        <FormField id="areaName" label="Area name" required maxLength={150} value={area.name}
          onChange={(e) => setArea({ ...area, name: e.target.value })} error={areaErrors.name?.join(" ")} />
        <FormField id="areaLat" label="Centre latitude" type="number" step="any" required value={area.centreLatitude}
          onChange={(e) => setArea({ ...area, centreLatitude: e.target.value })} error={areaErrors.centrelatitude?.join(" ")} />
        <FormField id="areaLng" label="Centre longitude" type="number" step="any" required value={area.centreLongitude}
          onChange={(e) => setArea({ ...area, centreLongitude: e.target.value })} error={areaErrors.centrelongitude?.join(" ")} />
        <FormField id="areaRadius" label="Radius (km)" type="number" step="any" min="0.1" max="500" required
          value={area.radiusKm} onChange={(e) => setArea({ ...area, radiusKm: e.target.value })}
          error={areaErrors.radiuskm?.join(" ")} />
        <button type="submit" className="button" disabled={busy}>
          Add area
        </button>
      </form>
    </div>
  );
}
