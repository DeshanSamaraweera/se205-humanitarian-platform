import { useCallback, useEffect, useState } from "react";
import { addStock, getResourceTypes, getStock, replenishStock } from "../api/index.js";
import FormField from "../components/FormField.jsx";

const EMPTY = { resourceTypeId: "", locationName: "", latitude: "", longitude: "", quantity: 0, reorderLevel: 0 };

export default function ManageStockPage() {
  const [stock, setStock] = useState([]);
  const [types, setTypes] = useState([]);
  const [loadError, setLoadError] = useState(null);
  const [form, setForm] = useState(EMPTY);
  const [fieldErrors, setFieldErrors] = useState({});
  const [amounts, setAmounts] = useState({});
  const [message, setMessage] = useState("");
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    try {
      const [items, resourceTypes] = await Promise.all([getStock(), getResourceTypes()]);
      setStock(items);
      setTypes(resourceTypes);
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

  async function replenish(item) {
    const quantity = Number(amounts[item.id]);
    setError(null);
    setMessage("");
    try {
      await replenishStock(item.id, quantity);
      setAmounts({ ...amounts, [item.id]: "" });
      setMessage(`Added ${quantity} to ${item.resourceName} at ${item.locationName}.`);
      await load();
    } catch (err) {
      setError(err.errors && err.errors.quantity ? err.errors.quantity.join(" ") : err.message);
      await load();
    }
  }

  async function addLocation(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setFieldErrors({});
    setMessage("");
    try {
      await addStock({
        resourceTypeId: form.resourceTypeId,
        locationName: form.locationName,
        latitude: Number(form.latitude),
        longitude: Number(form.longitude),
        quantity: Number(form.quantity),
        reorderLevel: Number(form.reorderLevel)
      });
      setMessage("Stock location added.");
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
        <h1>Manage stock</h1>
        <p>See what is held where, add units when new supplies arrive, and start stock at a new location.</p>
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

      {stock.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>Stock by location</caption>
            <thead>
              <tr>
                <th scope="col">Resource</th>
                <th scope="col">Location</th>
                <th scope="col">On hand</th>
                <th scope="col">Reserved</th>
                <th scope="col">Available</th>
                <th scope="col">Add units</th>
              </tr>
            </thead>
            <tbody>
              {stock.map((item) => (
                <tr key={item.id}>
                  <th scope="row">{item.resourceName}</th>
                  <td>{item.locationName}</td>
                  <td>
                    {item.onHand} {item.unit}
                  </td>
                  <td>{item.reserved}</td>
                  <td>
                    {item.available}
                    {item.isLow ? " (low)" : ""}
                  </td>
                  <td>
                    <label className="visually-hidden" htmlFor={`add-${item.id}`}>
                      Units to add to {item.resourceName} at {item.locationName}
                    </label>
                    <input id={`add-${item.id}`} type="number" min="1" max="1000000" style={{ width: "6rem" }}
                      value={amounts[item.id] ?? ""} onChange={(e) => setAmounts({ ...amounts, [item.id]: e.target.value })} />{" "}
                    <button type="button" className="button button-quiet" disabled={!amounts[item.id]}
                      onClick={() => replenish(item)}>
                      Add
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <form className="stack form-narrow" onSubmit={addLocation}>
        <h2>Start stock at a new location</h2>

        <div className="field">
          <label htmlFor="resourceTypeId">Resource</label>
          <select id="resourceTypeId" required value={form.resourceTypeId} onChange={update("resourceTypeId")}
            aria-invalid={firstError("resourcetypeid") ? "true" : undefined}>
            <option value="">Choose a resource</option>
            {types.map((type) => (
              <option key={type.id} value={type.id}>
                {type.name} ({type.unit})
              </option>
            ))}
          </select>
          {firstError("resourcetypeid") && <p className="field-error">{firstError("resourcetypeid")}</p>}
        </div>

        <FormField id="locationName" label="Location name" required maxLength={120} value={form.locationName}
          onChange={update("locationName")} error={firstError("locationname")} />
        <FormField id="stockLatitude" label="Latitude" type="number" step="any" required value={form.latitude}
          onChange={update("latitude")} error={firstError("latitude")} />
        <FormField id="stockLongitude" label="Longitude" type="number" step="any" required value={form.longitude}
          onChange={update("longitude")} error={firstError("longitude")} />
        <FormField id="quantity" label="Starting quantity" type="number" min="0" required value={form.quantity}
          onChange={update("quantity")} error={firstError("quantity")} />
        <FormField id="reorderLevel" label="Reorder level" type="number" min="0" required value={form.reorderLevel}
          onChange={update("reorderLevel")} error={firstError("reorderlevel")}
          hint="Stock is marked low when the available amount drops to this number." />

        <button type="submit" className="button" disabled={busy}>
          {busy ? "Saving" : "Add stock location"}
        </button>
      </form>
    </div>
  );
}
