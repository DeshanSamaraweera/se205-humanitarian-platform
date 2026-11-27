import { Link } from "react-router-dom";

export default function NotFoundPage() {
  return (
    <div className="stack">
      <header className="page-header">
        <h1>Page not found</h1>
      </header>
      <p>
        This address doesn't exist. Go back to the <Link to="/">dashboard</Link>.
      </p>
    </div>
  );
}
