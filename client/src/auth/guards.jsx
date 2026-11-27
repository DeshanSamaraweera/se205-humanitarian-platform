import { Navigate, Outlet, useLocation } from "react-router-dom";
import { formatRole } from "../format.js";
import { useAuth } from "./AuthContext.jsx";

// Signed-out visitors are sent to the sign-in page and come back to where they were going.
export function RequireAuth() {
  const { user } = useAuth();
  const location = useLocation();

  if (!user) return <Navigate to="/login" replace state={{ from: location }} />;
  return <Outlet />;
}

// The API checks permissions too; this only decides what the screen shows.
export function RequirePermission({ permission, children }) {
  const { user, hasPermission } = useAuth();

  if (hasPermission(permission)) return children;

  return (
    <div className="stack">
      <header className="page-header">
        <h1>You don't have access to this page</h1>
      </header>
      <p>
        Your role ({user.roles.map(formatRole).join(", ")}) doesn't include this. If you need it, ask your
        administrator to change your role.
      </p>
    </div>
  );
}
