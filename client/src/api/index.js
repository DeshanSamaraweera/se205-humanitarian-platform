import { request } from "./client.js";

export const getHealth = () => request("/api/health", { auth: false });

export const login = (email, password) =>
  request("/api/auth/login", { method: "POST", body: { email, password }, auth: false });

export const register = ({ email, password, fullName, phone }) =>
  request("/api/auth/register", { method: "POST", body: { email, password, fullName, phone: phone || null }, auth: false });

export function getAuditEvents({ entityType, entityId, take }) {
  const query = new URLSearchParams();
  if (entityType) query.set("entityType", entityType);
  if (entityId) query.set("entityId", entityId);
  query.set("take", String(take ?? 50));
  return request(`/api/audit?${query.toString()}`);
}

export const submitRequest = (payload) => request("/api/requests", { method: "POST", body: payload });

export const getMyRequests = () => request("/api/requests/mine");

export const getRequest = (id) => request(`/api/requests/${id}`);

export const getReviewQueue = () => request("/api/requests/review-queue");

export const decideRecommendation = (recommendationId, payload) =>
  request(`/api/recommendations/${recommendationId}/decision`, { method: "POST", body: payload });

export const getActiveRequests = () => request("/api/requests/active");

export const getAllocationPlan = (id) => request(`/api/requests/${id}/allocation`);

export const allocate = (id, payload) => request(`/api/requests/${id}/allocation`, { method: "POST", body: payload });

export const advance = (id, step) => request(`/api/requests/${id}/advance`, { method: "POST", body: { step } });

export const getMyNotifications = () => request("/api/notifications/mine");

export const getMetrics = () => request("/api/metrics");
