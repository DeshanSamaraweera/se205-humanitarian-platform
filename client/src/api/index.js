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

export const geocodeAddress = (q) => request(`/api/maps/geocode?q=${encodeURIComponent(q)}`);

export const getShelters = () => request("/api/shelters");

export const getPublicShelters = () => request("/api/shelters/public");

export const createShelter = (payload) => request("/api/shelters", { method: "POST", body: payload });

export const updateShelter = (id, payload) => request(`/api/shelters/${id}`, { method: "PUT", body: payload });

export const getStock = () => request("/api/stock");

export const getResourceTypes = () => request("/api/stock/resource-types");

export const addStock = (payload) => request("/api/stock", { method: "POST", body: payload });

export const replenishStock = (id, quantity) =>
  request(`/api/stock/${id}/replenish`, { method: "POST", body: { quantity } });

export const getVolunteers = () => request("/api/volunteers");

export const registerVolunteer = (payload) => request("/api/volunteers", { method: "POST", body: payload });

export const updateVolunteer = (id, payload) => request(`/api/volunteers/${id}`, { method: "PUT", body: payload });

export const verifyVolunteer = (id) => request(`/api/volunteers/${id}/verify`, { method: "POST" });

export const getVolunteerTasks = () => request("/api/volunteers/tasks");

export const createVolunteerTask = (payload) => request("/api/volunteers/tasks", { method: "POST", body: payload });

export const getTaskMatches = (id) => request(`/api/volunteers/tasks/${id}/matches`);

export const assignTask = (id, volunteerId) =>
  request(`/api/volunteers/tasks/${id}/assign`, { method: "POST", body: { volunteerId } });

export const respondToTask = (id, accepted, note) =>
  request(`/api/volunteers/tasks/${id}/respond`, { method: "POST", body: { accepted, note: note || null } });

export const completeTask = (id, hours, notes) =>
  request(`/api/volunteers/tasks/${id}/complete`, { method: "POST", body: { hours, notes: notes || null } });

export const cancelTask = (id) => request(`/api/volunteers/tasks/${id}/cancel`, { method: "POST" });

export const getDonations = () => request("/api/donations");

export const recordDonation = (payload) => request("/api/donations", { method: "POST", body: payload });

export const reviewDonation = (id, clear, note) =>
  request(`/api/donations/${id}/review`, { method: "POST", body: { clear, note: note || null } });

export const getDonationSummary = () => request("/api/donations/summary");

export const createCampaign = (payload) => request("/api/donations/campaigns", { method: "POST", body: payload });

export const addExpenditure = (campaignId, payload) =>
  request(`/api/donations/campaigns/${campaignId}/expenditures`, { method: "POST", body: payload });

export const getAdminUsers = () => request("/api/admin/users");

export const createAdminUser = (payload) => request("/api/admin/users", { method: "POST", body: payload });

export const changeUserRole = (id, role) => request(`/api/admin/users/${id}/role`, { method: "PUT", body: { role } });

export const setUserActive = (id, isActive) =>
  request(`/api/admin/users/${id}/active`, { method: "PUT", body: { isActive } });

export const getAdminRoles = () => request("/api/admin/roles");

export const getOrganisations = () => request("/api/admin/organisations");

export const createOrganisation = (payload) => request("/api/admin/organisations", { method: "POST", body: payload });

export const getCrises = () => request("/api/crises");

export const createCrisis = (payload) => request("/api/crises", { method: "POST", body: payload });

export const changeCrisisStatus = (id, status) =>
  request(`/api/crises/${id}/status`, { method: "PUT", body: { status } });

export const addCrisisArea = (id, payload) => request(`/api/crises/${id}/areas`, { method: "POST", body: payload });
