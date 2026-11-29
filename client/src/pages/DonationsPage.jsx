import { useCallback, useEffect, useState } from "react";
import { getDonations, getDonationSummary, recordDonation, reviewDonation } from "../api/index.js";
import FormField from "../components/FormField.jsx";
import { formatDateTime, formatMoney } from "../format.js";
import StatusChip from "../components/StatusChip.jsx";
import { DONATION_CATEGORIES, DONATION_STATUS_LABELS, DONATION_STATUS_TONE } from "../labels.js";

const EMPTY = {
  donorName: "",
  donorEmail: "",
  campaignId: "",
  type: "Monetary",
  category: "General",
  amount: "",
  materialDescription: "",
  quantity: ""
};

function Stat({ label, value, hint }) {
  return (
    <div className="stat">
      <dt>{label}</dt>
      <dd>{value}</dd>
      {hint && <p className="field-hint">{hint}</p>}
    </div>
  );
}

export default function DonationsPage() {
  const [summary, setSummary] = useState(null);
  const [donations, setDonations] = useState([]);
  const [loadError, setLoadError] = useState(null);
  const [form, setForm] = useState(EMPTY);
  const [fieldErrors, setFieldErrors] = useState({});
  const [notes, setNotes] = useState({});
  const [message, setMessage] = useState("");
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    try {
      const [s, d] = await Promise.all([getDonationSummary(), getDonations()]);
      setSummary(s);
      setDonations(d);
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
  const campaigns = (summary?.campaigns ?? []).filter((c) => c.id && c.isActive);

  async function record(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setFieldErrors({});
    setMessage("");
    const money = form.type === "Monetary";
    try {
      const created = await recordDonation({
        donorName: form.donorName,
        donorEmail: form.donorEmail || null,
        campaignId: form.campaignId || null,
        type: form.type,
        category: form.category,
        amount: money ? Number(form.amount) : 0,
        materialDescription: money ? null : form.materialDescription,
        quantity: money ? null : Number(form.quantity)
      });
      setMessage(
        created.status === "FlaggedForReview"
          ? `Recorded, but flagged for review: ${created.flagReason}`
          : "Donation recorded."
      );
      setForm(EMPTY);
      await load();
    } catch (err) {
      setFieldErrors(err.errors || {});
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  async function review(donation, clear) {
    setError(null);
    setMessage("");
    try {
      await reviewDonation(donation.id, clear, notes[donation.id]);
      setMessage(clear ? "Donation cleared. It now counts towards the funds." : "Donation rejected.");
      await load();
    } catch (err) {
      setError(err.message);
    }
  }

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Donations</h1>
        <p>Record gifts, review unusual ones, and see what has come in and gone out. All amounts are in US dollars.</p>
      </header>

      {loadError && (
        <p className="notice notice-error" role="alert">
          {loadError}
        </p>
      )}
      {message && <p role="status">{message}</p>}
      {error && !Object.keys(fieldErrors).length && (
        <p className="notice notice-error" role="alert">
          {error}
        </p>
      )}

      {summary && (
        <>
          <dl className="stats">
            <Stat label="Raised" value={formatMoney(summary.totalRaised)} hint="Cleared and recorded gifts of money" />
            <Stat label="Spent" value={formatMoney(summary.totalSpent)} />
            <Stat label="Still held" value={formatMoney(summary.balance)} />
            <Stat label="Awaiting review" value={summary.awaitingReview} hint="Not counted until cleared" />
          </dl>

          {summary.campaigns.length > 0 && (
            <div className="table-wrap">
              <table>
                <caption>Transparency report by campaign</caption>
                <thead>
                  <tr>
                    <th scope="col">Campaign</th>
                    <th scope="col">Goal</th>
                    <th scope="col">Raised</th>
                    <th scope="col">Spent</th>
                    <th scope="col">Held</th>
                    <th scope="col">Of goal</th>
                    <th scope="col">Donors</th>
                  </tr>
                </thead>
                <tbody>
                  {summary.campaigns.map((c) => (
                    <tr key={c.id ?? "none"}>
                      <th scope="row">{c.name}</th>
                      <td>{c.goal > 0 ? formatMoney(c.goal) : "None"}</td>
                      <td>{formatMoney(c.raised)}</td>
                      <td>{formatMoney(c.spent)}</td>
                      <td>{formatMoney(c.balance)}</td>
                      <td>
                        {c.goal > 0 ? (
                          <>
                            <progress max="100" value={Math.min(100, c.percentOfGoal)} aria-label={`${c.name} progress`} />
                            <span> {c.percentOfGoal}%</span>
                          </>
                        ) : (
                          "n/a"
                        )}
                      </td>
                      <td>{c.donors}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}

          {summary.byCategory.length > 0 && (
            <div className="table-wrap">
              <table>
                <caption>Money by category</caption>
                <thead>
                  <tr>
                    <th scope="col">Category</th>
                    <th scope="col">Raised</th>
                    <th scope="col">Spent</th>
                  </tr>
                </thead>
                <tbody>
                  {summary.byCategory.map((c) => (
                    <tr key={c.category}>
                      <th scope="row">{c.category}</th>
                      <td>{formatMoney(c.raised)}</td>
                      <td>{formatMoney(c.spent)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </>
      )}

      {donations.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>Donations, those needing review first</caption>
            <thead>
              <tr>
                <th scope="col">Donor</th>
                <th scope="col">Gift</th>
                <th scope="col">Campaign</th>
                <th scope="col">Status</th>
                <th scope="col">Received</th>
                <th scope="col">Review</th>
              </tr>
            </thead>
            <tbody>
              {donations.map((d) => (
                <tr key={d.id}>
                  <th scope="row">{d.donorName}</th>
                  <td>
                    {d.type === "Monetary"
                      ? `${formatMoney(d.amount)} (${d.category})`
                      : `${d.quantity} x ${d.materialDescription}`}
                  </td>
                  <td>{d.campaignName ?? "None"}</td>
                  <td>
                    <StatusChip tone={DONATION_STATUS_TONE[d.status]}>{DONATION_STATUS_LABELS[d.status] ?? d.status}</StatusChip>
                    {d.flagReason && <span className="field-hint"> {d.flagReason}</span>}
                    {d.reviewNote && <span className="field-hint"> Note: {d.reviewNote}</span>}
                  </td>
                  <td>{formatDateTime(d.receivedAtUtc)}</td>
                  <td>
                    {d.status === "FlaggedForReview" && (
                      <div className="stack">
                        <label className="visually-hidden" htmlFor={`note-${d.id}`}>
                          Review note for {d.donorName}
                        </label>
                        <input id={`note-${d.id}`} placeholder="Note (needed to reject)" maxLength={500}
                          value={notes[d.id] ?? ""} onChange={(e) => setNotes({ ...notes, [d.id]: e.target.value })} />
                        <div className="button-row">
                          <button type="button" className="button" onClick={() => review(d, true)}>
                            Clear<span className="visually-hidden"> donation from {d.donorName}</span>
                          </button>
                          <button type="button" className="button button-quiet" onClick={() => review(d, false)}>
                            Reject<span className="visually-hidden"> donation from {d.donorName}</span>
                          </button>
                        </div>
                      </div>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <form className="stack form-narrow" onSubmit={record}>
        <h2>Record a donation</h2>

        <FormField id="donorName" label="Donor name" required maxLength={120} value={form.donorName}
          onChange={update("donorName")} error={firstError("donorname")} />
        <FormField id="donorEmail" label="Donor email (optional)" type="email" value={form.donorEmail}
          onChange={update("donorEmail")} error={firstError("donoremail")}
          hint="The same email is treated as the same donor." />

        <div className="field">
          <label htmlFor="campaignId">Campaign (optional)</label>
          <select id="campaignId" value={form.campaignId} onChange={update("campaignId")}>
            <option value="">No campaign</option>
            {campaigns.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </select>
          {firstError("campaignid") && <p className="field-error">{firstError("campaignid")}</p>}
        </div>

        <div className="field">
          <label htmlFor="type">Type of gift</label>
          <select id="type" value={form.type} onChange={update("type")}>
            <option value="Monetary">Money</option>
            <option value="Material">Goods</option>
          </select>
        </div>

        <div className="field">
          <label htmlFor="category">Category</label>
          <select id="category" value={form.category} onChange={update("category")}>
            {DONATION_CATEGORIES.map((c) => (
              <option key={c} value={c}>
                {c}
              </option>
            ))}
          </select>
        </div>

        {form.type === "Monetary" ? (
          <FormField id="amount" label="Amount (USD)" type="number" step="0.01" min="0.01" required value={form.amount}
            onChange={update("amount")} error={firstError("amount")} />
        ) : (
          <>
            <FormField id="materialDescription" label="What was donated" required maxLength={300}
              value={form.materialDescription} onChange={update("materialDescription")}
              error={firstError("materialdescription")} />
            <FormField id="quantity" label="Quantity" type="number" min="1" required value={form.quantity}
              onChange={update("quantity")} error={firstError("quantity")} />
          </>
        )}

        <button type="submit" className="button" disabled={busy}>
          {busy ? "Saving" : "Record donation"}
        </button>
      </form>
    </div>
  );
}
