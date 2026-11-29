import { useCallback, useEffect, useState } from "react";
import { Link, useLocation, useParams } from "react-router-dom";
import { getRequest } from "../api/index.js";
import { useAuth } from "../auth/AuthContext.jsx";
import AllocationPanel from "../components/AllocationPanel.jsx";
import DecisionPanel from "../components/DecisionPanel.jsx";
import UrgencyBadge from "../components/UrgencyBadge.jsx";
import { formatDateTime, percent, shortId, snippet } from "../format.js";
import StatusChip from "../components/StatusChip.jsx";
import StatusTrack from "../components/StatusTrack.jsx";
import { CATEGORY_LABELS, REQUEST_STATUS_TONE, STATUS_LABELS } from "../labels.js";

export default function RequestDetailPage() {
  const { id } = useParams();
  const location = useLocation();
  const { hasPermission } = useAuth();
  const canReview = hasPermission("requests.review");
  const canDecide = hasPermission("ai.decide");
  const canAllocate = hasPermission("resources.allocate");
  const isStaff = canReview || canAllocate;

  const [state, setState] = useState({ status: "loading", detail: null, error: null });
  const [notice, setNotice] = useState(
    location.state && location.state.justSubmitted ? "Your request was received. This page updates by itself." : null
  );
  const [duplicateInfo, setDuplicateInfo] = useState({});

  const load = useCallback(async () => {
    try {
      const detail = await getRequest(id);
      setState({ status: "ready", detail, error: null });
    } catch (error) {
      setState({
        status: "error",
        detail: null,
        error: error.status === 404 ? "We couldn't find this request." : error.message
      });
    }
  }, [id]);

  useEffect(() => {
    setState({ status: "loading", detail: null, error: null });
    load();
  }, [load]);

  // While the assessment is still running, look again every few seconds.
  const status = state.detail ? state.detail.status : null;
  useEffect(() => {
    if (status !== "Submitted") return undefined;
    const timer = setInterval(load, 4000);
    return () => clearInterval(timer);
  }, [status, load]);

  // Reviewers see what the possible duplicates say.
  const duplicateKey =
    canReview && state.detail && state.detail.recommendation
      ? state.detail.recommendation.duplicates.map((item) => item.requestId).join(",")
      : "";
  useEffect(() => {
    if (!duplicateKey) return undefined;
    let cancelled = false;
    Promise.all(duplicateKey.split(",").map((duplicateId) => getRequest(duplicateId).catch(() => null))).then((items) => {
      if (cancelled) return;
      const found = {};
      items.forEach((item) => {
        if (item) found[item.id] = item;
      });
      setDuplicateInfo(found);
    });
    return () => {
      cancelled = true;
    };
  }, [duplicateKey]);

  const backLink = canReview
    ? { to: "/review", label: "Back to the review queue" }
    : canAllocate
      ? { to: "/work", label: "Back to active work" }
      : { to: "/requests", label: "Back to my requests" };

  if (state.status === "loading") return <p role="status">Loading the request.</p>;

  if (state.status === "error") {
    return (
      <div className="stack">
        <p className="notice notice-error" role="alert">
          {state.error}
        </p>
        <p>
          <Link to={backLink.to}>{backLink.label}</Link>
        </p>
      </div>
    );
  }

  const detail = state.detail;
  const recommendation = detail.recommendation;
  const urgency = detail.finalUrgency ?? detail.declaredUrgency;
  const timeline = [
    { key: "received", at: detail.createdAtUtc, label: STATUS_LABELS.Submitted, note: null },
    ...detail.history.map((entry, index) => ({
      key: `${index}-${entry.to}`,
      at: entry.atUtc,
      label: STATUS_LABELS[entry.to] ?? entry.to,
      note: isStaff ? entry.note : null,
      by: isStaff && entry.byUserId ? shortId(entry.byUserId) : null
    }))
  ];
  const needsDecision = canDecide && recommendation && detail.status === "AwaitingReview" && !recommendation.isDecided;

  return (
    <div className="stack">
      <p>
        <Link to={backLink.to}>{backLink.label}</Link>
      </p>

      <header className="page-header">
        <h1>{CATEGORY_LABELS[detail.category] ?? detail.category}</h1>
        <p className="summary">
          <UrgencyBadge level={urgency} />{" "}
          <StatusChip tone={REQUEST_STATUS_TONE[detail.status]}>{STATUS_LABELS[detail.status] ?? detail.status}</StatusChip>
        </p>
      </header>

      <StatusTrack status={detail.status} />

      {notice && (
        <p className="notice notice-ok" role="status">
          {notice}
        </p>
      )}

      <section className="stack" aria-labelledby="request-details">
        <h2 id="request-details">The request</h2>
        <p>{detail.description}</p>
        <dl className="facts">
          <dt>People</dt>
          <dd>{detail.peopleAffected}</dd>
          {detail.addressText && (
            <>
              <dt>Where</dt>
              <dd>{detail.addressText}</dd>
            </>
          )}
          <dt>Declared urgency</dt>
          <dd>{detail.declaredUrgency}</dd>
          <dt>Sent</dt>
          <dd>{formatDateTime(detail.createdAtUtc)}</dd>
        </dl>
      </section>

      {canReview && recommendation && (
        <section className="stack" aria-labelledby="assessment">
          <h2 id="assessment">Assessment</h2>
          <p>
            Suggested: <strong>{CATEGORY_LABELS[recommendation.suggestedCategory]}</strong>, urgency{" "}
            <UrgencyBadge level={recommendation.suggestedUrgency} />, confidence {percent(recommendation.confidence)}.
          </p>
          <p>{recommendation.rationale}</p>
          <p className="field-hint">
            {recommendation.isFallback
              ? "Made by the built-in rules because the AI service was unavailable."
              : recommendation.provider === "rule-based"
                ? "Made by the built-in rules."
                : `Made by an AI service (${recommendation.provider}).`}
          </p>

          {recommendation.duplicates.length > 0 && (
            <div className="stack">
              <h3>Possible duplicates</h3>
              <ul className="plain-list">
                {recommendation.duplicates.map((candidate) => {
                  const info = duplicateInfo[candidate.requestId];
                  return (
                    <li key={candidate.requestId}>
                      <Link to={`/requests/${candidate.requestId}`}>
                        {info ? snippet(info.description, 100) : "Earlier request"}
                      </Link>{" "}
                      <span className="field-hint">
                        {percent(candidate.similarity)} similar{info ? `, ${STATUS_LABELS[info.status] ?? info.status}` : ""}
                      </span>
                    </li>
                  );
                })}
              </ul>
            </div>
          )}
        </section>
      )}

      {needsDecision && (
        <DecisionPanel
          detail={detail}
          duplicateInfo={duplicateInfo}
          onDecided={(updated, action) => {
            setState({ status: "ready", detail: updated, error: null });
            setNotice(action === "Deferred" ? "Saved. The request stays in the queue." : "Decision saved.");
          }}
          onConflict={() => {
            setNotice("Someone else changed this request at the same time. The page has been refreshed.");
            load();
          }}
        />
      )}

      {canAllocate && ["Approved", "Assigned", "InProgress", "Fulfilled"].includes(detail.status) && (
        <AllocationPanel requestId={detail.id} status={detail.status} onChanged={load} />
      )}

      <section className="stack" aria-labelledby="history">
        <h2 id="history">What has happened</h2>
        <ol className="timeline">
          {timeline.map((entry) => (
            <li key={entry.key}>
              <time dateTime={entry.at}>{formatDateTime(entry.at)}</time>: {entry.label}
              {entry.by ? ` (by ${entry.by})` : ""}
              {entry.note ? ` — ${entry.note}` : ""}
            </li>
          ))}
        </ol>
      </section>
    </div>
  );
}
