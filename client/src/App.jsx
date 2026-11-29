import { Route, Routes } from "react-router-dom";
import { RequireAuth, RequirePermission } from "./auth/guards.jsx";
import Layout from "./components/Layout.jsx";
import ActiveRequestsPage from "./pages/ActiveRequestsPage.jsx";
import AuditPage from "./pages/AuditPage.jsx";
import DashboardPage from "./pages/DashboardPage.jsx";
import LoginPage from "./pages/LoginPage.jsx";
import MyRequestsPage from "./pages/MyRequestsPage.jsx";
import ManageSheltersPage from "./pages/ManageSheltersPage.jsx";
import ManageStockPage from "./pages/ManageStockPage.jsx";
import AdminUsersPage from "./pages/AdminUsersPage.jsx";
import CampaignsPage from "./pages/CampaignsPage.jsx";
import CrisesPage from "./pages/CrisesPage.jsx";
import OrganisationsPage from "./pages/OrganisationsPage.jsx";
import DonationsPage from "./pages/DonationsPage.jsx";
import SafePlacesPage from "./pages/SafePlacesPage.jsx";
import VolunteersPage from "./pages/VolunteersPage.jsx";
import VolunteerTasksPage from "./pages/VolunteerTasksPage.jsx";
import MessagesPage from "./pages/MessagesPage.jsx";
import MetricsPage from "./pages/MetricsPage.jsx";
import NotFoundPage from "./pages/NotFoundPage.jsx";
import RegisterPage from "./pages/RegisterPage.jsx";
import RequestDetailPage from "./pages/RequestDetailPage.jsx";
import RequestHelpPage from "./pages/RequestHelpPage.jsx";
import ReviewQueuePage from "./pages/ReviewQueuePage.jsx";

function Restricted({ permission, children }) {
  return <RequirePermission permission={permission}>{children}</RequirePermission>;
}

export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/register" element={<RegisterPage />} />
      <Route element={<RequireAuth />}>
        <Route element={<Layout />}>
          <Route index element={<DashboardPage />} />
          <Route path="help/new" element={<Restricted permission="requests.create"><RequestHelpPage /></Restricted>} />
          <Route path="requests" element={<Restricted permission="requests.create"><MyRequestsPage /></Restricted>} />
          <Route path="requests/:id" element={<RequestDetailPage />} />
          <Route path="review" element={<Restricted permission="requests.review"><ReviewQueuePage /></Restricted>} />
          <Route path="work" element={<Restricted permission="resources.allocate"><ActiveRequestsPage /></Restricted>} />
          <Route path="shelters" element={<Restricted permission="shelters.manage"><ManageSheltersPage /></Restricted>} />
          <Route path="stock" element={<Restricted permission="resources.manage"><ManageStockPage /></Restricted>} />
          <Route path="safe-places" element={<SafePlacesPage />} />
          <Route path="volunteers" element={<Restricted permission="volunteers.manage"><VolunteersPage /></Restricted>} />
          <Route path="volunteer-tasks" element={<Restricted permission="volunteers.manage"><VolunteerTasksPage /></Restricted>} />
          <Route path="donations" element={<Restricted permission="donations.manage"><DonationsPage /></Restricted>} />
          <Route path="campaigns" element={<Restricted permission="donations.manage"><CampaignsPage /></Restricted>} />
          <Route path="messages" element={<MessagesPage />} />
          <Route path="reports" element={<Restricted permission="reports.view"><MetricsPage /></Restricted>} />
          <Route path="crises" element={<Restricted permission="crises.manage"><CrisesPage /></Restricted>} />
          <Route path="admin/users" element={<Restricted permission="users.manage"><AdminUsersPage /></Restricted>} />
          <Route path="admin/organisations" element={<Restricted permission="users.manage"><OrganisationsPage /></Restricted>} />
          <Route path="audit" element={<Restricted permission="audit.read"><AuditPage /></Restricted>} />
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Route>
    </Routes>
  );
}
