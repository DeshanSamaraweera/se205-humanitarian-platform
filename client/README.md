# Client

React (Vite) web client for the platform.

```bash
npm install
npm run dev      # http://localhost:5173, the API must be running on http://localhost:5080
npm run build    # production build in dist/
```

Set `VITE_API_URL` in `.env.local` if the API runs somewhere else (see `.env.example`).

## Structure
- `src/api/` talks to the API: one `request` helper (adds the token, turns errors into `ApiError`) and one function per endpoint.
- `src/auth/` holds the sign-in state and the route guards `RequireAuth` and `RequirePermission`.
- `src/navigation.js` lists the menu. An item with a `permission` is shown only to users who have it.
- `src/pages/` one file per screen.

To add a screen: create the page, add a route in `src/App.jsx` (wrap it in `RequirePermission` if it is restricted), and add a menu entry in `src/navigation.js`.
