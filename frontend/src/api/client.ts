export const NETWORK_MESSAGE = 'Cannot reach the server. Check that the backend is running, then try again.';
export const TIMEOUT_MESSAGE = 'The server did not answer in time. Try again: the same request will not be saved twice.';
// Long enough for a free-plan API that sleeps when idle to wake up (about a minute), short enough not to hang.
const REQUEST_TIMEOUT_MS = 90_000;

/** Aborts a request that gets no answer, so a button never stays on "Saving..." for ever. */
function timeoutSignal(ms: number): AbortSignal {
  if (typeof AbortSignal.timeout === 'function') return AbortSignal.timeout(ms);
  const controller = new AbortController();
  setTimeout(() => controller.abort(new DOMException('The operation timed out.', 'TimeoutError')), ms);
  return controller.signal;
}

export class ApiError extends Error {
  status: number;
  code?: string;
  fieldErrors: Record<string, string[]>;

  constructor(message: string, status: number, code?: string, fieldErrors: Record<string, string[]> = {}) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.fieldErrors = fieldErrors;
  }

  /** First message for a field (field name match ignores case). */
  fieldError(field: string): string | undefined {
    const key = Object.keys(this.fieldErrors).find((k) => k.toLowerCase() === field.toLowerCase());
    return key ? this.fieldErrors[key]?.[0] : undefined;
  }
}

export function getApiBaseUrl(): string {
  const runtime = window.__APP_CONFIG__?.apiBaseUrl;
  const base = runtime || import.meta.env.VITE_API_BASE_URL || 'http://localhost:8080';
  return base.replace(/\/+$/, '');
}

interface RequestOptions {
  method?: string;
  body?: unknown;
  idempotencyKey?: string;
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json' };
  if (options.body !== undefined) headers['Content-Type'] = 'application/json';
  if (options.idempotencyKey) headers['Idempotency-Key'] = options.idempotencyKey;

  let response: Response;
  try {
    response = await fetch(`${getApiBaseUrl()}${path}`, {
      method: options.method ?? 'GET',
      headers,
      body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
      signal: timeoutSignal(REQUEST_TIMEOUT_MS),
    });
  } catch (error) {
    if (error instanceof DOMException && error.name === 'TimeoutError') {
      throw new ApiError(TIMEOUT_MESSAGE, 0, 'timeout');
    }
    throw new ApiError(NETWORK_MESSAGE, 0, 'network_error');
  }

  const generic = `Something went wrong (HTTP ${response.status}). Please try again.`;
  if (response.ok) {
    if (response.status === 204) return undefined as T;
    try {
      return (await response.json()) as T;
    } catch {
      throw new ApiError(generic, response.status); // for example an HTML page from a proxy
    }
  }

  let problem: { detail?: unknown; code?: unknown; errors?: unknown } | null = null;
  try {
    problem = await response.json();
  } catch {
    problem = null;
  }
  if (problem && typeof problem.detail === 'string' && problem.detail) {
    const errors =
      problem.errors && typeof problem.errors === 'object' ? (problem.errors as Record<string, string[]>) : {};
    return Promise.reject(
      new ApiError(problem.detail, response.status, typeof problem.code === 'string' ? problem.code : undefined, errors),
    );
  }
  throw new ApiError(generic, response.status);
}
