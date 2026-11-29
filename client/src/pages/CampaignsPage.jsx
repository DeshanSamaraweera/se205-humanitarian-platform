import { useCallback, useEffect, useState } from "react";
import { addExpenditure, createCampaign, getDonationSummary } from "../api/index.js";
import FormField from "../components/FormField.jsx";
import { formatMoney } from "../format.js";
import { DONATION_CATEGORIES } from "../labels.js";

export default function CampaignsPage() {
  const [summary, setSummary] = useState(null);
  const [loadError, setLoadError] = useState(null);
  const [campaign, setCampaign] = useState({ name: "", description: "", goalAmount: "" });
  const [spend, setSpend] = useState({ campaignId: "", amount: "", category: "General", description: "" });
  const [campaignErrors, setCampaignErrors] = useState({});
  const [spendErrors, setSpendErrors] = useState({});
  const [message, setMessage] = useState("");
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    try {
      setSummary(await getDonationSummary());
      setLoadError(null);
    } catch (err) {
      setLoadError(err.message);
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  const campaigns = (summary?.campaigns ?? []).filter((c) => c.id);

  async function create(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setCampaignErrors({});
    setMessage("");
    try {
      await createCampaign({
        name: campaign.name,
        description: campaign.description || null,
        goalAmount: Number(campaign.goalAmount),
        endsOnUtc: null
      });
      setMessage("Campaign created.");
      setCampaign({ name: "", description: "", goalAmount: "" });
      await load();
    } catch (err) {
      setCampaignErrors(err.errors || {});
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  async function record(event) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setSpendErrors({});
    setMessage("");
    try {
      await addExpenditure(spend.campaignId, {
        amount: Number(spend.amount),
        category: spend.category,
        description: spend.description
      });
      setMessage("Spending recorded.");
      setSpend({ campaignId: spend.campaignId, amount: "", category: "General", description: "" });
      await load();
    } catch (err) {
      setSpendErrors(err.errors || {});
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Campaigns</h1>
        <p>Set up fundraising campaigns and record what is spent from them. Spending can never go above the money held.</p>
      </header>

      {loadError && (
        <p className="notice notice-error" role="alert">
          {loadError}
        </p>
      )}
      {message && <p role="status">{message}</p>}
      {error && !Object.keys(campaignErrors).length && !Object.keys(spendErrors).length && (
        <p className="notice notice-error" role="alert">
          {error}
        </p>
      )}

      {campaigns.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>Campaign funds</caption>
            <thead>
              <tr>
                <th scope="col">Campaign</th>
                <th scope="col">Goal</th>
                <th scope="col">Raised</th>
                <th scope="col">Spent</th>
                <th scope="col">Held</th>
                <th scope="col">Awaiting review</th>
              </tr>
            </thead>
            <tbody>
              {campaigns.map((c) => (
                <tr key={c.id}>
                  <th scope="row">{c.name}</th>
                  <td>{formatMoney(c.goal)}</td>
                  <td>{formatMoney(c.raised)}</td>
                  <td>{formatMoney(c.spent)}</td>
                  <td>{formatMoney(c.balance)}</td>
                  <td>{c.awaitingReview}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <form className="stack form-narrow" onSubmit={create}>
        <h2>Start a campaign</h2>
        <FormField id="campaignName" label="Name" required maxLength={150} value={campaign.name}
          onChange={(e) => setCampaign({ ...campaign, name: e.target.value })} error={campaignErrors.name?.join(" ")} />
        <FormField id="campaignDescription" label="Description (optional)" maxLength={2000} value={campaign.description}
          onChange={(e) => setCampaign({ ...campaign, description: e.target.value })} />
        <FormField id="goalAmount" label="Goal (USD)" type="number" min="1" step="0.01" required value={campaign.goalAmount}
          onChange={(e) => setCampaign({ ...campaign, goalAmount: e.target.value })} error={campaignErrors.goalamount?.join(" ")} />
        <button type="submit" className="button" disabled={busy}>
          Create campaign
        </button>
      </form>

      <form className="stack form-narrow" onSubmit={record}>
        <h2>Record spending</h2>
        <div className="field">
          <label htmlFor="spendCampaign">Campaign</label>
          <select id="spendCampaign" required value={spend.campaignId}
            onChange={(e) => setSpend({ ...spend, campaignId: e.target.value })}>
            <option value="">Choose a campaign</option>
            {campaigns.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name} ({formatMoney(c.balance)} held)
              </option>
            ))}
          </select>
        </div>
        <FormField id="spendAmount" label="Amount (USD)" type="number" min="0.01" step="0.01" required value={spend.amount}
          onChange={(e) => setSpend({ ...spend, amount: e.target.value })} error={spendErrors.amount?.join(" ")} />
        <div className="field">
          <label htmlFor="spendCategory">Category</label>
          <select id="spendCategory" value={spend.category} onChange={(e) => setSpend({ ...spend, category: e.target.value })}>
            {DONATION_CATEGORIES.map((c) => (
              <option key={c} value={c}>
                {c}
              </option>
            ))}
          </select>
        </div>
        <FormField id="spendDescription" label="What was it spent on" required maxLength={300} value={spend.description}
          onChange={(e) => setSpend({ ...spend, description: e.target.value })} error={spendErrors.description?.join(" ")} />
        <button type="submit" className="button" disabled={busy}>
          Record spending
        </button>
      </form>
    </div>
  );
}
