import { useEffect, useRef } from 'react';
import { NavLink, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { BranchProvider } from './branch/BranchContext';
import { BranchSelector } from './components/BranchSelector';
import { ErrorBoundary } from './components/ErrorBoundary';
import { PageHeader } from './components/ui';
import {
  IconAdmission, IconCollection, IconDues, IconSetup, IconStudents, LogoMark,
} from './components/icons';
import { SetupPage } from './pages/SetupPage';
import { AdmissionPage } from './pages/AdmissionPage';
import { StudentsPage } from './pages/StudentsPage';
import { StudentDetailPage } from './pages/StudentDetailPage';
import { CollectionsPage } from './pages/CollectionsPage';
import { DuesPage } from './pages/DuesPage';

const MENU = [
  { to: '/setup', label: 'Setup', icon: <IconSetup /> },
  { to: '/admission', label: 'Admission', icon: <IconAdmission /> },
  { to: '/students', label: 'Students', icon: <IconStudents /> },
  { to: '/collections', label: 'Daily collection', icon: <IconCollection /> },
  { to: '/dues', label: 'Due report', icon: <IconDues /> },
];

function NotFound() {
  return (
    <div>
      <PageHeader title="Page not found" />
      <p className="empty">Use the menu to go back.</p>
    </div>
  );
}

export function App() {
  const location = useLocation();
  const mainRef = useRef<HTMLElement>(null);
  const firstRender = useRef(true);

  // After a page change, start at the top and move focus to the new page, so keyboard and screen reader users land on it.
  useEffect(() => {
    if (firstRender.current) {
      firstRender.current = false;
      return;
    }
    window.scrollTo(0, 0);
    mainRef.current?.focus({ preventScroll: true });
  }, [location.pathname]);

  return (
    <BranchProvider>
      <a className="skip-link" href="#main">Skip to content</a>
      <div className="shell">
        <header className="sidebar">
          <div className="brand">
            <LogoMark />
            <strong className="brand-name">Student Fee &amp; Due Ledger</strong>
          </div>
          <nav className="nav" aria-label="Main">
            {MENU.map((m) => (
              <NavLink key={m.to} to={m.to} className="nav-link">
                {m.icon}
                <span>{m.label}</span>
              </NavLink>
            ))}
          </nav>
          <div className="sidebar-branch">
            <BranchSelector />
          </div>
        </header>
        <main id="main" ref={mainRef} className="content" tabIndex={-1}>
          <ErrorBoundary key={location.pathname}>
            <div className="page">
              <Routes>
                <Route path="/" element={<Navigate to="/students" replace />} />
                <Route path="/setup" element={<SetupPage />} />
                <Route path="/admission" element={<AdmissionPage />} />
                <Route path="/students" element={<StudentsPage />} />
                <Route path="/students/:id" element={<StudentDetailPage />} />
                <Route path="/collections" element={<CollectionsPage />} />
                <Route path="/dues" element={<DuesPage />} />
                <Route path="*" element={<NotFound />} />
              </Routes>
            </div>
          </ErrorBoundary>
        </main>
      </div>
    </BranchProvider>
  );
}
