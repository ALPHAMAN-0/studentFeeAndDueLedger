import { NavLink, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { BranchProvider } from './branch/BranchContext';
import { BranchSelector } from './components/BranchSelector';
import { ErrorBoundary } from './components/ErrorBoundary';
import { SetupPage } from './pages/SetupPage';
import { AdmissionPage } from './pages/AdmissionPage';
import { StudentsPage } from './pages/StudentsPage';
import { StudentDetailPage } from './pages/StudentDetailPage';
import { CollectionsPage } from './pages/CollectionsPage';
import { DuesPage } from './pages/DuesPage';

export function App() {
  const location = useLocation();
  return (
    <BranchProvider>
      <header className="topbar">
        <strong className="title">Student Fee &amp; Due Ledger</strong>
        <BranchSelector />
      </header>
      <nav className="nav">
        <NavLink to="/setup">Setup</NavLink>
        <NavLink to="/admission">ভর্তি (Admission)</NavLink>
        <NavLink to="/students">Students (Student তালিকা)</NavLink>
        <NavLink to="/collections">দৈনিক collection (Daily collection)</NavLink>
        <NavLink to="/dues">Due report</NavLink>
      </nav>
      <main>
        <ErrorBoundary key={location.pathname}>
          <Routes>
            <Route path="/" element={<Navigate to="/students" replace />} />
            <Route path="/setup" element={<SetupPage />} />
            <Route path="/admission" element={<AdmissionPage />} />
            <Route path="/students" element={<StudentsPage />} />
            <Route path="/students/:id" element={<StudentDetailPage />} />
            <Route path="/collections" element={<CollectionsPage />} />
            <Route path="/dues" element={<DuesPage />} />
            <Route path="*" element={<p>Page not found. Use the menu above to go back.</p>} />
          </Routes>
        </ErrorBoundary>
      </main>
    </BranchProvider>
  );
}
