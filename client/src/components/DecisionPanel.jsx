import { useState } from "react";
import { decideRecommendation } from "../api/index.js";
import { useAuth } from "../auth/AuthContext.jsx";
import { percent, snippet } from "../format.js";
import { CATEGORIES, CATEGORY_LABELS, URGENCIES } from "../labels.js";

// The coordinator's decision: approve, change, mark as a duplicate, decline, or decide later.
// The API enforces every rule here (reasons, the critical permission); the screen only guides.
export default function DecisionPanel({ detail, duplicateInfo, onDecided, onConflict }) {
  const { hasPermission } = useAuth();
  const recommendation = detail.recommendation;
  const duplicates = recommendation.duplicates;
  const canDecideCritical = hasPermission("ai.decide.critical");
  const isCritical = detail.declaredUrgency === "Critical" || recommendation.suggestedUrgency === "Critical";
  const blocked = isCritical && !canDecideCritical;

  const [mode, setMode] = useState(null);
  const [category, setCategory] = useState(recommendation.suggestedCategory);
  const [urgency, setUrgency] = useState(recommendation.suggestedUrgency);
  const [duplicateOf, setDuplicateOf] = useState(duplicates.length > 0 ? duplicates[0].requestId : "");
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState(null);
  const [fieldErrors, setFieldErrors] = useState({});

  function open(nextMode) {
    setMode(nextMode);
    setError(null);
    setFieldErrors({});
  }

  async function send(payload) {
    setBusy(true);
    setError(null);
    setFieldErrors({});
    try {
      const updated = await decideRecommendation(recommendation.id, payload);
      onDecided(updated, payload.action);
    } catch (err) {
      setError(err.message || "Something went wrong. Try again.");
      setFieldErrors(err.errors || {});
      if (err.status === 409) onConflict();
    } finally {
      setBusy(false);
    }
  }

  const reasonField = (
    <div className="field">
      <label htmlFor="reason">Reason (kept in the audit log)</label>
      <textarea
        id="reason"
        required
        value={reason}
        onChange={(event) => setReason(event.target.value)}
        aria-invalid={fieldErrors.reason ? "true" : undefined}
      />
      {fieldErrors.reason && <p className="field-error">{fieldErrors.reason.join(" ")}</p>}
    </div>
  );

  const cancelButton = (
    <button type="button" className="button button-quiet" onClick={() => open(null)}>
      Cancel
    </button>
  );

  return (
    <section className="panel stack" aria-labelledby="decision-title">
      <h2 id="decision-title">Your decision</h2>

      {blocked && (
        <p className="notice">
          This request is critical. Only an emergency coordinator can approve, change or decline it. You can still
          choose "Decide later" to keep it at the top of the queue.
        </p>
      )}

      {error && (
        <p className="notice notice-error" role="alert">
          {error}
        </p>
      )}

      <div className="button-row">
        <button type="button" className="button" disabled={busy || blocked} onClick={() => send({ action: "Approved" })}>
          Approve suggestion
        </button>
        <button type="button" className="button button-quiet" disabled={busy || blocked} onClick={() => open("change")}>
          Change
        </button>
        {duplicates.length > 0 && (
          <button type="button" className="button button-quiet" disabled={busy || blocked} onClick={() => open("duplicate")}>
            Mark as duplicate
          </button>
        )}
        <button type="button" className="button button-quiet" disabled={busy || blocked} onClick={() => open("decline")}>
          Decline
        </button>
        <button type="button" className="button button-quiet" disabled={busy} onClick={() => send({ action: "Deferred" })}>
          Decide later
        </button>
      </div>

      {mode === "change" && (
        <form
          className="stack"
          onSubmit={(event) => {
            event.preventDefault();
            send({ action: "Modified", reason, category, urgency });
          }}
        >
          <h3>Change the suggestion</h3>
          <div className="field">
            <label htmlFor="decision-category">Category</label>
            <select id="decision-category" value={category} onChange={(event) => setCategory(event.target.value)}>
              {CATEGORIES.map((item) => (
                <option key={item} value={item}>
                  {CATEGORY_LABELS[item]}
                </option>
              ))}
            </select>
          </div>
          <div className="field">
            <label htmlFor="decision-urgency">Urgency</label>
            <select id="decision-urgency" value={urgency} onChange={(event) => setUrgency(event.target.value)}>
              {URGENCIES.map((level) => (
                <option key={level} value={level} disabled={level === "Critical" && !canDecideCritical}>
                  {level}
                </option>
              ))}
            </select>
          </div>
          {reasonField}
          <div className="button-row">
            <button type="submit" className="button" disabled={busy}>
              Save change
            </button>
            {cancelButton}
          </div>
        </form>
      )}

      {mode === "duplicate" && (
        <form
          className="stack"
          onSubmit={(event) => {
            event.preventDefault();
            send({ action: "Modified", reason, duplicateOfRequestId: duplicateOf });
          }}
        >
          <h3>This request repeats an earlier one</h3>
          <fieldset className="choice-group">
            <legend>Which earlier request?</legend>
            {duplicates.map((candidate) => {
              const info = duplicateInfo[candidate.requestId];
              return (
                <label key={candidate.requestId} className="choice">
                  <input
                    type="radio"
                    name="duplicate-of"
                    value={candidate.requestId}
                    checked={duplicateOf === candidate.requestId}
                    onChange={() => setDuplicateOf(candidate.requestId)}
                  />
                  <span>
                    {info ? snippet(info.description, 100) : "Earlier request"}{" "}
                    <span className="field-hint">{percent(candidate.similarity)} similar</span>
                  </span>
                </label>
              );
            })}
          </fieldset>
          {reasonField}
          <p className="field-hint">The request is kept and linked to the earlier one. Nothing is deleted.</p>
          <div className="button-row">
            <button type="submit" className="button" disabled={busy}>
              Mark as duplicate
            </button>
            {cancelButton}
          </div>
        </form>
      )}

      {mode === "decline" && (
        <form
          className="stack"
          onSubmit={(event) => {
            event.preventDefault();
            send({ action: "Rejected", reason });
          }}
        >
          <h3>Decline this request</h3>
          <p>
            Use this for spam, tests, or requests we cannot help with. The person will see "Not accepted". If the
            request is real but the suggestion is wrong, use Change instead.
          </p>
          {reasonField}
          <div className="button-row">
            <button type="submit" className="button" disabled={busy}>
              Decline request
            </button>
            {cancelButton}
          </div>
        </form>
      )}
    </section>
  );
}
