import { useCallback, useEffect, useState } from "react";
import { createShelter, geocodeAddress, getShelters, updateShelter } from "../api/index.js";
import FormField from "../components/FormField.jsx";
import { FACILITIES, FACILITY_LABELS } from "../labels.js";

const EMPTY = { id: null, name: "", capacity: 50, latitude: "", longitude: "", address: "", facilities: [], isActive: true };

export default function ManageSheltersPage() {
  const [shelters, setShelters] = useState([]);
  const [loadError, setLoadError] = useState(null);
  const [form, setForm] = useState(EMPTY);
  const [fieldErrors, setFieldErrors] = useState({});
  const [message, setMessage] = useState("");
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    try {
      setShelters(await getShelters());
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

  function toggleFacility(name) {
    setForm({
      ...form,
      facilities: form.facilities.includes(name) ? form.facilities.filter((f) => f !== name) : [...form.facilities, name]
    });
  }

  function edit(shelter) {
    setForm({
      id: shelter.id,
      name: shelter.name,
      capacity: shelter.capacity,
      latitude: shelter.latitude,
      longitude: shelter.longitude,
      address: "",
      facilities: shelter.facilities,
      isActive: shelter.isActive
    });
    setFieldErrors({});
    setError(null);
    setMessage("");
  }

  async function findCoordinates() {
    if (form.address.trim().length < 3) {
      setMessage("Type an address first.");
      return;
    }
    setMessage("Looking up the address.");
    try {
      const result = await geocodeAddress(form.address.trim());
      if (!result.serviceAvailable) {
        setMessage("The map service isn't available right now. Type the coordinates instead.");
      } else if (!result.found) {
        setMessage("We couldn't find that address. Add the town or type the coordinates.");
      } else {
        setForm({ ...form, latitude: result.latitude, longitude: result.longitude });
        setMessage(`Coordinates found: ${result.displayName}.`);
      }
    } catch (err) {
      setMessage(err.message);
    }
  }

  async function save(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setFieldErrors({});
    setMessage("");
    const payload = {
      name: form.name,
      capacity: Number(form.capacity),
      latitude: Number(form.latitude),
      longitude: Number(form.longitude),
      facilities: form.facilities,
      isActive: form.isActive
    };
    try {
      if (form.id) await updateShelter(form.id, payload);
      else await createShelter(payload);
      setMessage(form.id ? "Shelter updated." : "Shelter added.");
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
        <h1>Manage shelters</h1>
        <p>Register shelters, set capacity and facilities, and close them when they are full or no longer needed.</p>
      </header>

      {loadError && (
        <p className="notice notice-error" role="alert">
          {loadError}
        </p>
      )}

      {shelters.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>Shelters</caption>
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">People</th>
                <th scope="col">Capacity</th>
                <th scope="col">Status</th>
                <th scope="col">Action</th>
              </tr>
            </thead>
            <tbody>
              {shelters.map((shelter) => (
                <tr key={shelter.id}>
                  <th scope="row">{shelter.name}</th>
                  <td>{shelter.occupancy}</td>
                  <td>{shelter.capacity}</td>
                  <td>{shelter.isActive ? "Open" : "Closed"}</td>
                  <td>
                    <button type="button" className="button button-quiet" onClick={() => edit(shelter)}>
                      Edit<span className="visually-hidden"> {shelter.name}</span>
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <form className="stack form-narrow" onSubmit={save} noValidate={false}>
        <h2>{form.id ? "Edit shelter" : "Add a shelter"}</h2>

        <FormField id="name" label="Name" required maxLength={120} value={form.name} onChange={update("name")}
          error={firstError("name")} />
        <FormField id="capacity" label="Capacity (people)" type="number" min="1" max="100000" required
          value={form.capacity} onChange={update("capacity")} error={firstError("capacity")} />

        <FormField id="address" label="Address (to find coordinates)" value={form.address} onChange={update("address")}
          hint="Optional. Type an address and choose the button, or type the coordinates yourself." />
        <p>
          <button type="button" className="button button-quiet" onClick={findCoordinates}>
            Find coordinates from the address
          </button>
        </p>

        <FormField id="latitude" label="Latitude" type="number" step="any" required value={form.latitude}
          onChange={update("latitude")} error={firstError("latitude")} />
        <FormField id="longitude" label="Longitude" type="number" step="any" required value={form.longitude}
          onChange={update("longitude")} error={firstError("longitude")} />

        <fieldset className="choice-group">
          <legend>Facilities</legend>
          {FACILITIES.map((name) => (
            <label key={name} className="choice">
              <input type="checkbox" checked={form.facilities.includes(name)} onChange={() => toggleFacility(name)} />
              <span>{FACILITY_LABELS[name]}</span>
            </label>
          ))}
          {firstError("facilities") && <p className="field-error">{firstError("facilities")}</p>}
        </fieldset>

        <label className="choice">
          <input type="checkbox" checked={form.isActive} onChange={() => setForm({ ...form, isActive: !form.isActive })} />
          <span>Open to new arrivals</span>
        </label>

        {message && <p role="status">{message}</p>}
        {error && !Object.keys(fieldErrors).length && (
          <p className="notice notice-error" role="alert">
            {error}
          </p>
        )}

        <div className="button-row">
          <button type="submit" className="button" disabled={busy}>
            {busy ? "Saving" : form.id ? "Save changes" : "Add shelter"}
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
