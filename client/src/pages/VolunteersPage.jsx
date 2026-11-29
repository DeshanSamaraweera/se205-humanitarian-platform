import { useCallback, useEffect, useState } from "react";
import { getVolunteers, registerVolunteer, updateVolunteer, verifyVolunteer } from "../api/index.js";
import FormField from "../components/FormField.jsx";
import { DAYS, SKILLS, SKILL_LABELS } from "../labels.js";

const EMPTY = {
  id: null,
  fullName: "",
  email: "",
  phone: "",
  latitude: "",
  longitude: "",
  skills: [],
  availableDays: [],
  isActive: true
};

const toggle = (list, value) => (list.includes(value) ? list.filter((x) => x !== value) : [...list, value]);
const numberOrNull = (value) => (value === "" || value === null ? null : Number(value));

export default function VolunteersPage() {
  const [volunteers, setVolunteers] = useState([]);
  const [loadError, setLoadError] = useState(null);
  const [form, setForm] = useState(EMPTY);
  const [fieldErrors, setFieldErrors] = useState({});
  const [message, setMessage] = useState("");
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    try {
      setVolunteers(await getVolunteers());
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

  function edit(volunteer) {
    setForm({
      id: volunteer.id,
      fullName: volunteer.fullName,
      email: volunteer.email ?? "",
      phone: volunteer.phone ?? "",
      latitude: volunteer.latitude ?? "",
      longitude: volunteer.longitude ?? "",
      skills: volunteer.skills,
      availableDays: volunteer.availableDays,
      isActive: volunteer.isActive
    });
    setFieldErrors({});
    setError(null);
    setMessage("");
  }

  async function verify(volunteer) {
    setError(null);
    setMessage("");
    try {
      await verifyVolunteer(volunteer.id);
      setMessage(`${volunteer.fullName} is verified and can now be given tasks.`);
      await load();
    } catch (err) {
      setError(err.message);
    }
  }

  async function save(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setFieldErrors({});
    setMessage("");
    const payload = {
      fullName: form.fullName,
      email: form.email || null,
      phone: form.phone || null,
      skills: form.skills,
      availableDays: form.availableDays,
      latitude: numberOrNull(form.latitude),
      longitude: numberOrNull(form.longitude),
      isActive: form.isActive
    };
    try {
      if (form.id) await updateVolunteer(form.id, payload);
      else await registerVolunteer(payload);
      setMessage(form.id ? "Volunteer updated." : "Volunteer registered. Verify them before giving them tasks.");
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
        <h1>Volunteers</h1>
        <p>Register volunteers with their skills and the days they can help. Verify them before assigning tasks.</p>
      </header>

      {loadError && (
        <p className="notice notice-error" role="alert">
          {loadError}
        </p>
      )}
      {message && <p role="status">{message}</p>}

      {volunteers.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>Registered volunteers</caption>
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Skills</th>
                <th scope="col">Days</th>
                <th scope="col">Status</th>
                <th scope="col">Done</th>
                <th scope="col">Action</th>
              </tr>
            </thead>
            <tbody>
              {volunteers.map((v) => (
                <tr key={v.id}>
                  <th scope="row">{v.fullName}</th>
                  <td>{v.skills.map((s) => SKILL_LABELS[s] ?? s).join(", ") || "None listed"}</td>
                  <td>{v.availableDays.map((d) => d.slice(0, 3)).join(", ") || "None listed"}</td>
                  <td>
                    {v.isVerified ? "Verified" : "Not verified"}
                    {v.isActive ? "" : ", not taking tasks"}
                  </td>
                  <td>
                    {v.tasksCompleted} tasks, {v.hoursCompleted} h
                  </td>
                  <td>
                    <div className="button-row">
                      {!v.isVerified && (
                        <button type="button" className="button" onClick={() => verify(v)}>
                          Verify<span className="visually-hidden"> {v.fullName}</span>
                        </button>
                      )}
                      <button type="button" className="button button-quiet" onClick={() => edit(v)}>
                        Edit<span className="visually-hidden"> {v.fullName}</span>
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <form className="stack form-narrow" onSubmit={save}>
        <h2>{form.id ? "Edit volunteer" : "Register a volunteer"}</h2>

        <FormField id="fullName" label="Full name" required maxLength={120} value={form.fullName}
          onChange={update("fullName")} error={firstError("fullname")} />
        <FormField id="email" label="Email (optional)" type="email" value={form.email} onChange={update("email")}
          error={firstError("email")} />
        <FormField id="phone" label="Phone (optional)" value={form.phone} onChange={update("phone")}
          error={firstError("phone")} />
        <FormField id="latitude" label="Base latitude (optional)" type="number" step="any" value={form.latitude}
          onChange={update("latitude")} error={firstError("latitude")}
          hint="Used to suggest volunteers who live close to a task." />
        <FormField id="longitude" label="Base longitude (optional)" type="number" step="any" value={form.longitude}
          onChange={update("longitude")} error={firstError("longitude")} />

        <fieldset className="choice-group">
          <legend>Skills</legend>
          {SKILLS.map((name) => (
            <label key={name} className="choice">
              <input type="checkbox" checked={form.skills.includes(name)}
                onChange={() => setForm({ ...form, skills: toggle(form.skills, name) })} />
              <span>{SKILL_LABELS[name]}</span>
            </label>
          ))}
          {firstError("skills") && <p className="field-error">{firstError("skills")}</p>}
        </fieldset>

        <fieldset className="choice-group">
          <legend>Days available</legend>
          {DAYS.map((name) => (
            <label key={name} className="choice">
              <input type="checkbox" checked={form.availableDays.includes(name)}
                onChange={() => setForm({ ...form, availableDays: toggle(form.availableDays, name) })} />
              <span>{name}</span>
            </label>
          ))}
        </fieldset>

        <label className="choice">
          <input type="checkbox" checked={form.isActive} onChange={() => setForm({ ...form, isActive: !form.isActive })} />
          <span>Taking tasks right now</span>
        </label>

        {error && !Object.keys(fieldErrors).length && (
          <p className="notice notice-error" role="alert">
            {error}
          </p>
        )}

        <div className="button-row">
          <button type="submit" className="button" disabled={busy}>
            {busy ? "Saving" : form.id ? "Save changes" : "Register volunteer"}
          </button>
          {form.id && (
            <button type="button" className="button button-quiet" onClick={() => setForm(EMPTY)}>
              Cancel
            </button>
          )}
        </div>
      </form>
    </div>
  );
}
