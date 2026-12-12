import type { ReactNode } from 'react';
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
  return <p className="muted">Loading {what}...</p>;
}

export function Empty({ children }: { children: ReactNode }) {
  return <p className="muted">{children}</p>;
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
    <button type="button" onClick={() => query.refetch()}>
      Try again
    </button>
  );
  if (query.error && query.data === undefined)
    return (
      <div>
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
