import { useEffect, useRef } from "react";
import { NavLink, Outlet, useLocation } from "react-router-dom";
import { useAuth } from "../auth/AuthContext.jsx";
import { formatRole } from "../format.js";
import { NAV_ITEMS } from "../navigation.js";

export default function Layout() {
  const { user, logout, hasPermission } = useAuth();
  const location = useLocation();
  const mainRef = useRef(null);

  // Move keyboard and screen-reader focus to the new page after navigating.
  useEffect(() => {
    if (mainRef.current) mainRef.current.focus();
  }, [location.pathname]);

  const items = NAV_ITEMS.filter((item) => !item.permission || hasPermission(item.permission));

  return (
    <div className="shell">
      <a className="skip-link" href="#main">
        Skip to main content
      </a>
      <aside className="sidebar">
        <p className="brand">Aid Coordination</p>
        <nav aria-label="Main">
          <ul className="nav-list">
            {items.map((item) => (
              <li key={item.to}>
                <NavLink to={item.to} end={item.end} className={({ isActive }) => (isActive ? "nav-link active" : "nav-link")}>
                  {item.label}
                </NavLink>
              </li>
            ))}
          </ul>
        </nav>
        <div className="account">
          <p className="account-name">{user.fullName}</p>
          <p className="account-role">{user.roles.map(formatRole).join(", ")}</p>
          <button type="button" className="button button-quiet" onClick={() => logout()}>
            Sign out
          </button>
        </div>
      </aside>
      <main id="main" ref={mainRef} tabIndex={-1}>
        <Outlet />
      </main>
    </div>
  );
}
