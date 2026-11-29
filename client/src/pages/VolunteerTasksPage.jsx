import { useCallback, useEffect, useState } from "react";
import {
  assignTask,
  cancelTask,
  completeTask,
  createVolunteerTask,
  getTaskMatches,
  getVolunteerTasks,
  respondToTask
} from "../api/index.js";
import FormField from "../components/FormField.jsx";
import { formatDateTime } from "../format.js";
import StatusChip from "../components/StatusChip.jsx";
import { SKILLS, SKILL_LABELS, TASK_STATUS_LABELS, TASK_STATUS_TONE } from "../labels.js";

const EMPTY = { title: "", description: "", skills: [], latitude: "", longitude: "", dueDate: "" };
const numberOrNull = (value) => (value === "" ? null : Number(value));

export default function VolunteerTasksPage() {
  const [tasks, setTasks] = useState([]);
  const [loadError, setLoadError] = useState(null);
  const [form, setForm] = useState(EMPTY);
  const [fieldErrors, setFieldErrors] = useState({});
  const [selectedId, setSelectedId] = useState(null);
  const [matches, setMatches] = useState(null);
  const [note, setNote] = useState("");
  const [hours, setHours] = useState("");
  const [message, setMessage] = useState("");
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    try {
      setTasks(await getVolunteerTasks());
      setLoadError(null);
    } catch (err) {
      setLoadError(err.message);
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  const selected = tasks.find((t) => t.id === selectedId) ?? null;
  const update = (field) => (event) => setForm({ ...form, [field]: event.target.value });
  const firstError = (field) => (fieldErrors[field] ? fieldErrors[field].join(" ") : undefined);

  function select(task) {
    setSelectedId(task.id);
    setMatches(null);
    setNote("");
    setHours("");
    setError(null);
    setMessage("");
  }

  async function run(action, success) {
    setBusy(true);
    setError(null);
    setMessage("");
    try {
      await action();
      setMessage(success);
      setMatches(null);
      setNote("");
      setHours("");
      await load();
    } catch (err) {
      setError(err.message);
      await load();
    } finally {
      setBusy(false);
    }
  }

  async function suggest() {
    setError(null);
    try {
      setMatches(await getTaskMatches(selected.id));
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
      await createVolunteerTask({
        title: form.title,
        description: form.description || null,
        requiredSkills: form.skills,
        latitude: numberOrNull(form.latitude),
        longitude: numberOrNull(form.longitude),
        dueAtUtc: form.dueDate ? new Date(`${form.dueDate}T09:00:00Z`).toISOString() : null
      });
      setMessage("Task created.");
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
        <h1>Volunteer tasks</h1>
        <p>Create tasks, see suggested volunteers, assign one, record their answer and log the hours worked.</p>
      </header>

      {loadError && (
        <p className="notice notice-error" role="alert">
          {loadError}
        </p>
      )}
      {message && <p role="status">{message}</p>}
      {error && (
        <p className="notice notice-error" role="alert">
          {error}
        </p>
      )}

      {tasks.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>Tasks</caption>
            <thead>
              <tr>
                <th scope="col">Task</th>
                <th scope="col">Needs</th>
                <th scope="col">Status</th>
                <th scope="col">Volunteer</th>
                <th scope="col">Action</th>
              </tr>
            </thead>
            <tbody>
              {tasks.map((task) => (
                <tr key={task.id}>
                  <th scope="row">{task.title}</th>
                  <td>{task.requiredSkills.map((s) => SKILL_LABELS[s] ?? s).join(", ") || "No special skills"}</td>
                  <td>
                    <StatusChip tone={TASK_STATUS_TONE[task.status]}>{TASK_STATUS_LABELS[task.status] ?? task.status}</StatusChip>
                  </td>
                  <td>{task.assignedVolunteerName ?? "Nobody yet"}</td>
                  <td>
                    <button type="button" className="button button-quiet" onClick={() => select(task)}>
                      Open<span className="visually-hidden"> {task.title}</span>
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {selected && (
        <section className="panel stack" aria-labelledby="task-title">
          <h2 id="task-title">{selected.title}</h2>
          <p>{selected.description || "No description."}</p>
          <p className="field-hint">
            {TASK_STATUS_LABELS[selected.status]}
            {selected.dueAtUtc ? `, due ${formatDateTime(selected.dueAtUtc)}` : ""}
            {selected.assignedVolunteerName ? `, with ${selected.assignedVolunteerName}` : ""}
          </p>
          {selected.responseNote && <p>Volunteer's note: {selected.responseNote}</p>}
          {selected.status === "Completed" && (
            <p>
              Completed in {selected.hoursWorked} hours.{selected.completionNotes ? ` ${selected.completionNotes}` : ""}
            </p>
          )}

          {selected.status === "Open" && (
            <div className="stack">
              <p>
                <button type="button" className="button" onClick={suggest}>
                  Suggest volunteers
                </button>
              </p>
              {matches && matches.length === 0 && (
                <p role="status">No verified, available volunteers. Verify someone on the Volunteers page.</p>
              )}
              {matches && matches.length > 0 && (
                <div className="table-wrap">
                  <table>
                    <caption>Suggested volunteers, best first. You choose.</caption>
                    <thead>
                      <tr>
                        <th scope="col">Volunteer</th>
                        <th scope="col">Score</th>
                        <th scope="col">Why</th>
                        <th scope="col">Action</th>
                      </tr>
                    </thead>
                    <tbody>
                      {matches.map((m) => (
                        <tr key={m.volunteerId}>
                          <th scope="row">{m.fullName}</th>
                          <td>{m.score}/100</td>
                          <td>
                            {m.rationale}
                            {m.missingSkills.length > 0 &&
                              ` Missing: ${m.missingSkills.map((s) => SKILL_LABELS[s] ?? s).join(", ")}.`}
                          </td>
                          <td>
                            <button type="button" className="button" disabled={busy}
                              onClick={() => run(() => assignTask(selected.id, m.volunteerId), `Assigned to ${m.fullName}.`)}>
                              Assign<span className="visually-hidden"> {m.fullName}</span>
                            </button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          )}

          {selected.status === "Assigned" && (
            <div className="stack">
              <div className="field">
                <label htmlFor="note">Note from the volunteer (optional)</label>
                <input id="note" value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} />
              </div>
              <div className="button-row">
                <button type="button" className="button" disabled={busy}
                  onClick={() => run(() => respondToTask(selected.id, true, note), "Recorded as accepted.")}>
                  Volunteer accepted
                </button>
                <button type="button" className="button button-quiet" disabled={busy}
                  onClick={() => run(() => respondToTask(selected.id, false, note), "Recorded as declined. The task is open again.")}>
                  Volunteer declined
                </button>
              </div>
            </div>
          )}

          {selected.status === "Accepted" && (
            <div className="stack">
              <div className="field">
                <label htmlFor="hours">Hours worked</label>
                <input id="hours" type="number" step="0.25" min="0.25" max="240" value={hours}
                  onChange={(e) => setHours(e.target.value)} />
              </div>
              <div className="field">
                <label htmlFor="completionNotes">What was done (optional)</label>
                <input id="completionNotes" value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} />
              </div>
              <p>
                <button type="button" className="button" disabled={busy || !hours}
                  onClick={() => run(() => completeTask(selected.id, Number(hours), note), "Task completed and hours recorded.")}>
                  Mark as completed
                </button>
              </p>
            </div>
          )}

          {["Open", "Assigned", "Accepted"].includes(selected.status) && (
            <p>
              <button type="button" className="button button-quiet" disabled={busy}
                onClick={() => run(() => cancelTask(selected.id), "Task cancelled.")}>
                Cancel this task
              </button>
            </p>
          )}
        </section>
      )}

      <form className="stack form-narrow" onSubmit={create}>
        <h2>Create a task</h2>

        <FormField id="title" label="Title" required maxLength={150} value={form.title} onChange={update("title")}
          error={firstError("title")} />
        <div className="field">
          <label htmlFor="description">Details (optional)</label>
          <textarea id="description" rows={3} maxLength={2000} value={form.description} onChange={update("description")} />
        </div>
        <FormField id="dueDate" label="Due date (optional)" type="date" value={form.dueDate} onChange={update("dueDate")} />
        <FormField id="taskLatitude" label="Latitude (optional)" type="number" step="any" value={form.latitude}
          onChange={update("latitude")} error={firstError("latitude")} />
        <FormField id="taskLongitude" label="Longitude (optional)" type="number" step="any" value={form.longitude}
          onChange={update("longitude")} error={firstError("longitude")} />

        <fieldset className="choice-group">
          <legend>Skills needed</legend>
          {SKILLS.map((name) => (
            <label key={name} className="choice">
              <input type="checkbox" checked={form.skills.includes(name)}
                onChange={() =>
                  setForm({ ...form, skills: form.skills.includes(name) ? form.skills.filter((s) => s !== name) : [...form.skills, name] })
                } />
              <span>{SKILL_LABELS[name]}</span>
            </label>
          ))}
        </fieldset>

        <button type="submit" className="button" disabled={busy}>
          {busy ? "Saving" : "Create task"}
        </button>
      </form>
    </div>
  );
}
