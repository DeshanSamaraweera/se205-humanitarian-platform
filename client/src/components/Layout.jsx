import { useEffect, useRef, useState } from "react";
import { NavLink, Outlet, useLocation } from "react-router-dom";
import { useAuth } from "../auth/AuthContext.jsx";
import { formatRole } from "../format.js";
import { visibleGroups } from "../navigation.js";

export default function Layout() {
  const { user, logout, hasPermission } = useAuth();
  const location = useLocation();
  const mainRef = useRef(null);
  const [menuOpen, setMenuOpen] = useState(false);

  // Move keyboard and screen-reader focus to the new page after navigating, and close the phone menu.
  useEffect(() => {
    setMenuOpen(false);
    if (mainRef.current) mainRef.current.focus();
  }, [location.pathname]);

  const groups = visibleGroups(hasPermission);

  return (
    <div className="shell">
      <a className="skip-link" href="#main">
        Skip to main content
      </a>
      <aside className={menuOpen ? "sidebar is-open" : "sidebar"}>
        <div className="sidebar-top">
          <p className="brand">
            <span className="brand-mark" aria-hidden="true">
              +
            </span>
            <span className="brand-text">
              Aid Coordination
              <small>Crisis response</small>
            </span>
          </p>
          <button
            type="button"
            className="button button-quiet menu-toggle"
            aria-expanded={menuOpen}
            aria-controls="sidebar-body"
            onClick={() => setMenuOpen((open) => !open)}
          >
            {menuOpen ? "Close menu" : "Menu"}
          </button>
        </div>

        <div id="sidebar-body" className="sidebar-body">
          <nav aria-label="Main">
            {groups.map((group, index) => (
              <div key={group.label ?? "top"} className="nav-group">
                {group.label && (
                  <p className="nav-group-title" id={`nav-group-${index}`}>
                    {group.label}
                  </p>
                )}
                <ul className="nav-list" aria-labelledby={group.label ? `nav-group-${index}` : undefined}>
                  {group.items.map((item) => (
                    <li key={item.to}>
                      <NavLink
                        to={item.to}
                        end={item.end}
                        className={({ isActive }) => (isActive ? "nav-link active" : "nav-link")}
                      >
                        {item.label}
                      </NavLink>
                    </li>
                  ))}
                </ul>
              </div>
            ))}
          </nav>

          <div className="account">
            <p className="account-name">{user.fullName}</p>
            <p className="account-role">{user.roles.map(formatRole).join(", ")}</p>
            <button type="button" className="button button-quiet" onClick={() => logout()}>
              Sign out
            </button>
          </div>
        </div>
      </aside>
      <main id="main" ref={mainRef} tabIndex={-1}>
        <Outlet />
      </main>
    </div>
  );
}
