import { useState } from "react";
import { useNavigate } from "react-router-dom";
import * as api from "../api/index.js";
import FormField from "../components/FormField.jsx";
import { CATEGORIES, CATEGORY_LABELS, URGENCIES, URGENCY_HELP } from "../labels.js";

export default function RequestHelpPage() {
  const navigate = useNavigate();
  const [form, setForm] = useState({
    category: "Food",
    declaredUrgency: "Medium",
    description: "",
    peopleAffected: 1,
    addressText: ""
  });
  const [location, setLocation] = useState(null);
  const [locationMessage, setLocationMessage] = useState("");
  const [error, setError] = useState(null);
  const [fieldErrors, setFieldErrors] = useState({});
  const [busy, setBusy] = useState(false);

  const update = (field) => (event) => setForm({ ...form, [field]: event.target.value });
  const firstError = (field) => (fieldErrors[field] ? fieldErrors[field].join(" ") : undefined);

  function addMyLocation() {
    if (!navigator.geolocation) {
      setLocationMessage("This browser can't share your location. Type your address or a nearby landmark instead.");
      return;
    }
    setLocationMessage("Finding your location.");
    navigator.geolocation.getCurrentPosition(
      (position) => {
        setLocation({ latitude: position.coords.latitude, longitude: position.coords.longitude });
        setLocationMessage(`Location added (accurate to about ${Math.round(position.coords.accuracy)} metres).`);
      },
      () => setLocationMessage("We couldn't get your location. Type your address or a nearby landmark instead."),
      { enableHighAccuracy: true, timeout: 10000 }
    );
  }

  async function findAddressOnMap() {
    if (form.addressText.trim().length < 3) {
      setLocationMessage("Type your address first, then choose \"Find this address on the map\".");
      return;
    }
    setLocationMessage("Looking up the address.");
    try {
      const result = await api.geocodeAddress(form.addressText.trim());
      if (!result.serviceAvailable) {
        setLocationMessage("The map service isn't available right now. Use your current location, or send the request with the address only.");
      } else if (!result.found) {
        setLocationMessage("We couldn't find that address. Add the town or district, or use your current location.");
      } else {
        setLocation({ latitude: result.latitude, longitude: result.longitude });
        setLocationMessage(`Location found: ${result.displayName}.`);
      }
    } catch (err) {
      setLocationMessage(err.message || "We couldn't look up the address. Try again.");
    }
  }

  async function handleSubmit(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setFieldErrors({});
    try {
      const created = await api.submitRequest({
        category: form.category,
        declaredUrgency: form.declaredUrgency,
        description: form.description,
        peopleAffected: Number(form.peopleAffected),
        addressText: form.addressText || null,
        latitude: location ? location.latitude : null,
        longitude: location ? location.longitude : null
      });
      navigate(`/requests/${created.id}`, { state: { justSubmitted: true } });
    } catch (err) {
      setFieldErrors(err.errors || {});
      setError(err.message || "Something went wrong. Try again.");
      setBusy(false);
    }
  }

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Ask for help</h1>
        <p>Tell us what is needed. Someone will review your request and you can follow it here.</p>
      </header>

      <p className="notice">If someone is in immediate danger, call your local emergency number first.</p>

      {error && (
        <p className="notice notice-error" role="alert">
          {error}
        </p>
      )}

      <form className="stack form-narrow" onSubmit={handleSubmit}>
        <div className="field">
          <label htmlFor="category">What do you need?</label>
          <select id="category" value={form.category} onChange={update("category")}>
            {CATEGORIES.map((category) => (
              <option key={category} value={category}>
                {CATEGORY_LABELS[category]}
              </option>
            ))}
          </select>
          {firstError("category") && <p className="field-error">{firstError("category")}</p>}
        </div>

        <fieldset className="choice-group">
          <legend>How urgent is it?</legend>
          {URGENCIES.map((level) => (
            <label key={level} className="choice">
              <input
                type="radio"
                name="urgency"
                value={level}
                checked={form.declaredUrgency === level}
                onChange={update("declaredUrgency")}
              />
              <span>
                <strong>{level}</strong> <span className="field-hint">{URGENCY_HELP[level]}</span>
              </span>
            </label>
          ))}
          {firstError("declaredurgency") && <p className="field-error">{firstError("declaredurgency")}</p>}
        </fieldset>

        <div className="field">
          <label htmlFor="description">What is happening?</label>
          <textarea
            id="description"
            required
            value={form.description}
            onChange={update("description")}
            aria-invalid={firstError("description") ? "true" : undefined}
            aria-describedby="description-hint"
          />
          <p id="description-hint" className="field-hint">
            Say what is needed and who needs it. You don't need to include names or phone numbers.
          </p>
          {firstError("description") && <p className="field-error">{firstError("description")}</p>}
        </div>

        <FormField
          id="peopleAffected"
          label="How many people need help?"
          type="number"
          min="1"
          max="10000"
          required
          value={form.peopleAffected}
          onChange={update("peopleAffected")}
          error={firstError("peopleaffected")}
        />

        <FormField
          id="addressText"
          label="Where are you? (optional)"
          hint="An address, or a landmark close by."
          value={form.addressText}
          onChange={update("addressText")}
        />

        <div className="stack">
          <button type="button" className="button button-quiet" onClick={findAddressOnMap}>
            Find this address on the map
          </button>
          <button type="button" className="button button-quiet" onClick={addMyLocation}>
            Use my current location
          </button>
          {locationMessage && <p role="status">{locationMessage}</p>}
          {firstError("latitude") && <p className="field-error">{firstError("latitude")}</p>}
        </div>

        <button type="submit" className="button" disabled={busy}>
          {busy ? "Sending" : "Send request"}
        </button>
      </form>
    </div>
  );
}
