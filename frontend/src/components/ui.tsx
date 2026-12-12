import { useEffect, type ReactNode } from 'react';
import { ApiError } from '../api/client';

export function ErrorMessage({ error }: { error: unknown }) {
  if (!error) return null;
  const message = error instanceof Error ? error.message : 'Something went wrong. Please try again.';
  return (
    <p role="alert" className="error-text">
      {message}
    </p>
  );
}

export function FieldError({ error, field }: { error: unknown; field: string }) {
  if (!(error instanceof ApiError)) return null;
  const msg = error.fieldError(field);
  return msg ? <span className="field-error">{msg}</span> : null;
}

export function Loading({ what = 'data' }: { what?: string }) {
  return <p className="loading" role="status">Loading {what}...</p>;
}

export function Empty({ children }: { children: ReactNode }) {
  return <p className="empty">{children}</p>;
}

/** The page title row: the h1, an optional line above it, and optional controls on the right. */
export function PageHeader({ title, above, children }: { title: string; above?: ReactNode; children?: ReactNode }) {
  useEffect(() => {
    document.title = `${title} - Student Fee & Due Ledger`;
  }, [title]);
  return (
    <header className="page-header">
      <div className="page-title">
        {above}
        <h1>{title}</h1>
      </div>
      {children && <div className="page-actions">{children}</div>}
    </header>
  );
}

export function QueryState({
  query,
  what,
  children,
}: {
  query: { isLoading: boolean; error: unknown; data?: unknown; refetch: () => unknown };
  what: string;
  children: ReactNode;
}) {
  if (query.isLoading) return <Loading what={what} />;
  const retry = (
    <button type="button" className="btn-sm" onClick={() => query.refetch()}>
      Try again
    </button>
  );
  if (query.error && query.data === undefined)
    return (
      <div className="load-error">
        <ErrorMessage error={query.error} />
        {retry}
      </div>
    );
  // Only a refresh failed: keep what is on screen (it may hold a receipt just saved) and say so.
  return (
    <>
      {query.error ? (
        <div className="refresh-error">
          <ErrorMessage error={query.error} />
          <p className="muted">The figures below may be out of date.</p>
          {retry}
        </div>
      ) : null}
      {children}
    </>
  );
}
