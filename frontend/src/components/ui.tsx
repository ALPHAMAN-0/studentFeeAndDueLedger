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
  query: { isLoading: boolean; error: unknown; refetch: () => unknown };
  what: string;
  children: ReactNode;
}) {
  if (query.isLoading) return <Loading what={what} />;
  if (query.error)
    return (
      <div>
        <ErrorMessage error={query.error} />
        <button type="button" onClick={() => query.refetch()}>
          Try again
        </button>
      </div>
    );
  return <>{children}</>;
}
