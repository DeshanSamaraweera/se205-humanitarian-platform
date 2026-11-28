import { useCallback, useEffect, useState } from "react";
import { advance, allocate, getAllocationPlan } from "../api/index.js";
import { ACTION_LABELS } from "../labels.js";

// What is needed, what is proposed, what is short, and the next step. The API checks every rule;
// this panel shows the proposal and sends the coordinator's confirmation.
export default function AllocationPanel({ requestId, status, onChanged }) {
  const [plan, setPlan] = useState(null);
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const [shelterId, setShelterId] = useState("");

  const load = useCallback(async () => {
    try {
      const next = await getAllocationPlan(requestId);
      setPlan(next);
      setError(null);
      const recommended = next.shelter && next.shelter.recommended;
      setShelterId((current) => current || (recommended ? recommended.shelterId : ""));
    } catch (err) {
      setError(err.message);
    }
  }, [requestId]);

  useEffect(() => {
    load();
  }, [load, status]);

  async function run(action) {
    setBusy(true);
    setError(null);
    try {
      if (action === "Allocate") {
        const payload = plan.shelter
          ? { shelterId }
          : { lines: plan.lines.map((line) => ({ inventoryId: line.inventoryId, quantity: line.quantity })) };
        await allocate(requestId, payload);
      } else {
        await advance(requestId, action);
      }
      await load();
      onChanged();
    } catch (err) {
      setError(err.message || "Something went wrong. Try again.");
      await load();
    } finally {
      setBusy(false);
    }
  }

  if (!plan) {
    return error ? (
      <p className="notice notice-error" role="alert">
        {error}
      </p>
    ) : (
      <p role="status">Loading the allocation.</p>
    );
  }

  return (
    <section className="panel stack" aria-labelledby="allocation-title">
      <h2 id="allocation-title">Resources</h2>

      {error && (
        <p className="notice notice-error" role="alert">
          {error}
        </p>
      )}

      {plan.need && (
        <p>
          Needed: <strong>{plan.need.quantity} {plan.need.unit}</strong> of {plan.need.label.toLowerCase()} (
          {plan.need.basis}). Already promised: {plan.need.alreadyAllocated}. Still needed: {plan.need.remaining}.
        </p>
      )}

      <p>{plan.rationale}</p>
      <p className="field-hint">Method: {plan.strategy}</p>

      {plan.lines.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>Proposed stock</caption>
            <thead>
              <tr>
                <th scope="col">Where</th>
                <th scope="col">Available</th>
                <th scope="col">Proposed</th>
                <th scope="col">Distance</th>
              </tr>
            </thead>
            <tbody>
              {plan.lines.map((line) => (
                <tr key={line.inventoryId}>
                  <td>{line.locationName}</td>
                  <td>{line.available}</td>
                  <td>{line.quantity} {line.unit}</td>
                  <td>{line.distanceKm == null ? "unknown" : `${line.distanceKm} km`}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {plan.shortfall > 0 && (
        <p className="notice" role="status">
          Shortage: {plan.shortfall} short. Confirm what is available now. The rest stays open and is not lost.
        </p>
      )}

      {plan.shelter && plan.shelter.options.length > 0 && (
        <fieldset className="choice-group">
          <legend>Shelter for {plan.shelter.peopleToPlace} people</legend>
          {plan.shelter.options.map((option) => (
            <label key={option.shelterId} className="choice">
              <input
                type="radio"
                name="shelter"
                value={option.shelterId}
                checked={shelterId === option.shelterId}
                onChange={() => setShelterId(option.shelterId)}
                disabled={option.available < plan.shelter.peopleToPlace}
              />
              <span>
                {option.name}{" "}
                <span className="field-hint">
                  room for {option.available} of {option.capacity}
                  {option.distanceKm == null ? "" : `, ${option.distanceKm} km`}
                </span>
              </span>
            </label>
          ))}
        </fieldset>
      )}

      {plan.existing.length > 0 && (
        <div className="stack">
          <h3>Already arranged</h3>
          <ul className="plain-list">
            {plan.existing.map((item) => (
              <li key={item.id}>
                {item.description}: {item.quantity} {item.unit} <span className="field-hint">{item.status}</span>
              </li>
            ))}
          </ul>
        </div>
      )}

      <div className="button-row">
        {plan.actions.map((action) => (
          <button
            key={action}
            type="button"
            className="button"
            disabled={busy || (action === "Allocate" && plan.shelter && !shelterId)}
            onClick={() => run(action)}
          >
            {ACTION_LABELS[action] ?? action}
          </button>
        ))}
        {plan.actions.length === 0 && <p className="field-hint">Nothing to do on this request right now.</p>}
      </div>
    </section>
  );
}
