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
