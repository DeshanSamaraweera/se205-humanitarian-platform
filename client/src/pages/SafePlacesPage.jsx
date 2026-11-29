import { useEffect, useState } from "react";
import { getPublicShelters } from "../api/index.js";
import { FACILITY_LABELS } from "../labels.js";

function mapLink(shelter) {
  return `https://www.openstreetmap.org/?mlat=${shelter.latitude}&mlon=${shelter.longitude}#map=16/${shelter.latitude}/${shelter.longitude}`;
}

function levelFor(percent) {
  if (percent >= 90) return "full";
  if (percent >= 70) return "busy";
  return "ok";
}

export default function SafePlacesPage() {
  const [state, setState] = useState({ status: "loading", items: [], error: null });

  useEffect(() => {
    let cancelled = false;
    getPublicShelters()
      .then((items) => {
        if (!cancelled) setState({ status: "ready", items, error: null });
      })
      .catch((error) => {
        if (!cancelled) setState({ status: "error", items: [], error: error.message });
      });
    return () => {
      cancelled = true;
    };
  }, []);

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Safe places</h1>
        <p>Open shelters and how many places are free. Numbers change as people arrive.</p>
      </header>

      {state.status === "loading" && <p role="status">Loading the list.</p>}

      {state.status === "error" && (
        <p className="notice notice-error" role="alert">
          {state.error}
        </p>
      )}

      {state.status === "ready" && state.items.length === 0 && <p role="status">No shelters are open right now.</p>}

      {state.items.length > 0 && (
        <ul className="shelter-grid plain-grid">
          {state.items.map((shelter) => {
            const percent = shelter.capacity > 0 ? Math.round((100 * (shelter.capacity - shelter.available)) / shelter.capacity) : 0;
            return (
              <li key={shelter.id} className="shelter-card">
                <h2>{shelter.name}</h2>
                <p className="shelter-free">
                  <strong>{shelter.available}</strong> free places <span className="field-hint">of {shelter.capacity}</span>
                </p>
                <div className="meter" aria-hidden="true">
                  <span style={{ width: `${percent}%` }} data-level={levelFor(percent)} />
                </div>
                <p className="field-hint">{percent}% full</p>
                <p className="chips">
                  {shelter.facilities.length === 0 ? (
                    <span className="chip" data-tone="neutral">
                      Basic shelter
                    </span>
                  ) : (
                    shelter.facilities.map((f) => (
                      <span key={f} className="chip" data-tone="info">
                        {FACILITY_LABELS[f] ?? f}
                      </span>
                    ))
                  )}
                </p>
                <p>
                  <a href={mapLink(shelter)} target="_blank" rel="noopener noreferrer">
                    Open map<span className="visually-hidden"> for {shelter.name}</span>
                  </a>
                </p>
              </li>
            );
          })}
        </ul>
      )}
    </div>
  );
}
