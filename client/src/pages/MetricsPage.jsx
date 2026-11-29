import { useEffect, useState } from "react";
import { getMetrics } from "../api/index.js";
import { formatDateTime, formatMinutes } from "../format.js";
import { STATUS_LABELS } from "../labels.js";

function Stat({ label, value, hint }) {
  return (
    <div className="stat">
      <dt>{label}</dt>
      <dd>{value}</dd>
      {hint && <p className="field-hint">{hint}</p>}
    </div>
  );
}

function Meter({ label, value }) {
  return (
    <>
      <progress max="100" value={value} aria-label={label} />
      <span> {value}%</span>
    </>
  );
}

export default function MetricsPage() {
  const [state, setState] = useState({ status: "loading", data: null, error: null });
  const [reloads, setReloads] = useState(0);

  useEffect(() => {
    let cancelled = false;
    getMetrics()
      .then((data) => {
        if (!cancelled) setState({ status: "ready", data, error: null });
      })
      .catch((error) => {
        if (!cancelled) setState((previous) => ({ status: "error", data: previous.data, error: error.message }));
      });
    return () => {
      cancelled = true;
    };
  }, [reloads]);

  // The figures change while people work, so look again every 30 seconds.
  useEffect(() => {
    const timer = setInterval(() => setReloads((count) => count + 1), 30000);
    return () => clearInterval(timer);
  }, []);

  const data = state.data;

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Reports</h1>
        <p>
          How the response is going.
          {data ? ` Updated ${formatDateTime(data.generatedAtUtc)}.` : ""}{" "}
          <button type="button" className="button button-quiet" onClick={() => setReloads(reloads + 1)}>
            Refresh
          </button>
        </p>
      </header>

      {state.status === "loading" && <p role="status">Loading the figures.</p>}

      {state.status === "error" && (
        <p className="notice notice-error" role="alert">
          {state.error}
        </p>
      )}

      {data && (
        <>
          <section className="stack" aria-labelledby="cases-title">
            <h2 id="cases-title">Cases</h2>
            <dl className="stats">
              <Stat label="Unresolved" value={data.cases.unresolved} hint={`of ${data.cases.total} requests`} />
              <Stat label="Unresolved and critical" value={data.cases.unresolvedCritical} />
              <Stat
                label="Average response"
                value={formatMinutes(data.response.averageMinutes)}
                hint={
                  data.response.measured === 0
                    ? "Time from request to first decision"
                    : `Median ${formatMinutes(data.response.medianMinutes)}, from ${data.response.measured} decided requests`
                }
              />
              <Stat
                label="AI override rate"
                value={data.ai.overrideRatePercent == null ? "No data yet" : `${data.ai.overrideRatePercent}%`}
                hint={
                  data.ai.decided === 0
                    ? "Share of AI suggestions a person changed or declined"
                    : `${data.ai.modified} changed and ${data.ai.rejected} declined of ${data.ai.decided} decided`
                }
              />
            </dl>

            <div className="table-wrap">
              <table>
                <caption>Requests by status</caption>
                <thead>
                  <tr>
                    <th scope="col">Status</th>
                    <th scope="col">Requests</th>
                  </tr>
                </thead>
                <tbody>
                  {data.cases.byStatus.map((row) => (
                    <tr key={row.status}>
                      <td>{STATUS_LABELS[row.status] ?? row.status}</td>
                      <td>{row.count}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>

          <section className="stack" aria-labelledby="stock-title">
            <h2 id="stock-title">Stock use</h2>
            {data.stock.length === 0 ? (
              <p>No stock is recorded.</p>
            ) : (
              <div className="table-wrap">
                <table>
                  <caption>Stock reserved, by resource</caption>
                  <thead>
                    <tr>
                      <th scope="col">Resource</th>
                      <th scope="col">On hand</th>
                      <th scope="col">Reserved</th>
                      <th scope="col">Available</th>
                      <th scope="col">Used</th>
                      <th scope="col">Low locations</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.stock.map((row) => (
                      <tr key={row.name}>
                        <th scope="row">{row.name}</th>
                        <td>
                          {row.onHand} {row.unit}
                        </td>
                        <td>{row.reserved}</td>
                        <td>{row.available}</td>
                        <td>
                          <Meter label={`${row.name} reserved`} value={row.utilisationPercent} />
                        </td>
                        <td>{row.locationsLow}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>

          <section className="stack" aria-labelledby="shelter-title">
            <h2 id="shelter-title">Shelter occupancy</h2>
            <p className="summary">
              {data.shelters.occupancy} of {data.shelters.capacity} places taken ({data.shelters.occupancyPercent}%).
            </p>
            {data.shelters.shelters.length > 0 && (
              <div className="table-wrap">
                <table>
                  <caption>Occupancy by shelter</caption>
                  <thead>
                    <tr>
                      <th scope="col">Shelter</th>
                      <th scope="col">Taken</th>
                      <th scope="col">Capacity</th>
                      <th scope="col">Occupancy</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.shelters.shelters.map((row) => (
                      <tr key={row.name}>
                        <th scope="row">{row.name}</th>
                        <td>{row.occupancy}</td>
                        <td>{row.capacity}</td>
                        <td>
                          <Meter label={`${row.name} occupancy`} value={row.occupancyPercent} />
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>

          <section className="stack" aria-labelledby="ai-title">
            <h2 id="ai-title">AI suggestions</h2>
            <p>
              {data.ai.recommendations} suggestions made, {data.ai.fallbacks} by the built-in rules because the AI
              service was unavailable. Of {data.ai.decided} decided: {data.ai.approved} approved, {data.ai.modified}{" "}
              changed, {data.ai.rejected} declined.
            </p>
          </section>
        </>
      )}
    </div>
  );
}
