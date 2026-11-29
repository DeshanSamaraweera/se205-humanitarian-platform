import { useEffect, useState } from "react";
import { getPublicShelters } from "../api/index.js";
import { FACILITY_LABELS } from "../labels.js";

function mapLink(shelter) {
  return `https://www.openstreetmap.org/?mlat=${shelter.latitude}&mlon=${shelter.longitude}#map=16/${shelter.latitude}/${shelter.longitude}`;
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
        <div className="table-wrap">
          <table>
            <caption>Open shelters</caption>
            <thead>
              <tr>
                <th scope="col">Shelter</th>
                <th scope="col">Free places</th>
                <th scope="col">What it offers</th>
                <th scope="col">Map</th>
              </tr>
            </thead>
            <tbody>
              {state.items.map((shelter) => (
                <tr key={shelter.id}>
                  <th scope="row">{shelter.name}</th>
                  <td>
                    {shelter.available} of {shelter.capacity}
                  </td>
                  <td>{shelter.facilities.map((f) => FACILITY_LABELS[f] ?? f).join(", ") || "Basic shelter"}</td>
                  <td>
                    <a href={mapLink(shelter)} target="_blank" rel="noopener noreferrer">
                      Open map<span className="visually-hidden"> for {shelter.name}</span>
                    </a>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
