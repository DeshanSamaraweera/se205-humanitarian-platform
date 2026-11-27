import { createContext, useCallback, useContext, useEffect, useMemo, useState } from "react";
import { setToken, setUnauthorizedHandler } from "../api/client.js";
import * as api from "../api/index.js";
import { parseUtc } from "../format.js";

// sessionStorage: the session ends when the tab closes. (An httpOnly cookie would be safer against XSS.)
const STORAGE_KEY = "aid.session";

const AuthContext = createContext(null);

function readSession() {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY);
    if (!raw) return null;
    const stored = JSON.parse(raw);
    return parseUtc(stored.expiresAtUtc) > new Date() ? stored : null;
  } catch {
    return null;
  }
}

export function AuthProvider({ children }) {
  const [session, setSession] = useState(() => {
    const stored = readSession();
    setToken(stored ? stored.accessToken : null);
    return stored;
  });
  const [notice, setNotice] = useState(null);

  const logout = useCallback((message) => {
    sessionStorage.removeItem(STORAGE_KEY);
    setToken(null);
    setSession(null);
    setNotice(typeof message === "string" ? message : null);
  }, []);

  // A 401 on a request that carried a token means the token is no longer accepted.
  useEffect(() => {
    setUnauthorizedHandler(() => logout("Your session has ended. Sign in again."));
    return () => setUnauthorizedHandler(null);
  }, [logout]);

  // Sign out at the moment the token expires.
  useEffect(() => {
    if (!session) return undefined;
    const msLeft = parseUtc(session.expiresAtUtc).getTime() - Date.now();
    const timer = setTimeout(() => logout("Your session expired. Sign in again."), Math.max(msLeft, 0));
    return () => clearTimeout(timer);
  }, [session, logout]);

  const login = useCallback(async (email, password) => {
    const result = await api.login(email, password);
    setToken(result.accessToken);
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(result));
    setSession(result);
    setNotice(null);
  }, []);

  const value = useMemo(
    () => ({
      user: session ? session.user : null,
      notice,
      login,
      logout,
      hasPermission: (permission) => (session ? session.user.permissions.includes(permission) : false)
    }),
    [session, notice, login, logout]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const context = useContext(AuthContext);
  if (!context) throw new Error("useAuth must be used inside AuthProvider");
  return context;
}
