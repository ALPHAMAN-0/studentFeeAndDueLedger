import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { apiRequest, ApiError, getApiBaseUrl } from './client';

function jsonResponse(status: number, body: unknown, contentType = 'application/problem+json') {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': contentType } });
}

describe('api client', () => {
  const fetchMock = vi.fn();
  beforeEach(() => {
    fetchMock.mockReset();
    vi.stubGlobal('fetch', fetchMock);
  });
  afterEach(() => {
    vi.unstubAllGlobals();
    delete window.__APP_CONFIG__;
  });

  it('returns parsed JSON on success', async () => {
    fetchMock.mockResolvedValue(jsonResponse(200, [{ id: 1 }], 'application/json'));
    await expect(apiRequest('/branches')).resolves.toEqual([{ id: 1 }]);
    expect(fetchMock.mock.calls[0][0]).toBe('http://localhost:8080/branches');
  });

  it('prefers the runtime config base URL', () => {
    window.__APP_CONFIG__ = { apiBaseUrl: 'https://api.example.test/' };
    expect(getApiBaseUrl()).toBe('https://api.example.test');
  });

  it('turns a 2xx response that is not JSON into the generic message, not a raw parser error', async () => {
    fetchMock.mockResolvedValue(new Response('<html>proxy page</html>', { status: 200, headers: { 'Content-Type': 'text/html' } }));
    const error = await apiRequest('/students').catch((e: unknown) => e);
    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).message).toMatch(/Something went wrong/);
  });

  it('gives every request a time limit', async () => {
    fetchMock.mockResolvedValue(jsonResponse(200, [], 'application/json'));
    await apiRequest('/students');
    const [, init] = fetchMock.mock.calls[0];
    expect(init.signal).toBeInstanceOf(AbortSignal);
  });

  it('says a timed-out request may be retried safely', async () => {
    fetchMock.mockRejectedValue(new DOMException('The operation timed out.', 'TimeoutError'));
    const error = (await apiRequest('/students').catch((e: unknown) => e)) as ApiError;
    expect(error.code).toBe('timeout');
    expect(error.message).toMatch(/did not answer in time/i);
  });

  it('sends JSON body and Idempotency-Key header', async () => {
    fetchMock.mockResolvedValue(jsonResponse(201, { id: 1 }, 'application/json'));
    await apiRequest('/students/1/payments', { method: 'POST', body: { amount: 5 }, idempotencyKey: 'key-1' });
    const [, init] = fetchMock.mock.calls[0];
    expect(init.method).toBe('POST');
    expect(init.headers['Idempotency-Key']).toBe('key-1');
    expect(init.headers['Content-Type']).toBe('application/json');
    expect(init.body).toBe(JSON.stringify({ amount: 5 }));
  });

  it('does not send Idempotency-Key when none given', async () => {
    fetchMock.mockResolvedValue(jsonResponse(200, [], 'application/json'));
    await apiRequest('/branches');
    expect(fetchMock.mock.calls[0][1].headers['Idempotency-Key']).toBeUndefined();
  });

  it('maps 422 amount_exceeds_due to its detail and code', async () => {
    fetchMock.mockResolvedValue(
      jsonResponse(422, {
        status: 422,
        detail: 'The amount 5,000 is more than the due 3,000.',
        code: 'amount_exceeds_due',
        errors: { amount: ['The amount 5,000 is more than the due 3,000.'] },
      }),
    );
    const err = await apiRequest<never>('/x', { method: 'POST', body: {} }).catch((e) => e as ApiError);
    expect(err).toBeInstanceOf(ApiError);
    expect(err.message).toBe('The amount 5,000 is more than the due 3,000.');
    expect(err.status).toBe(422);
    expect(err.code).toBe('amount_exceeds_due');
    expect(err.fieldErrors.amount).toEqual(['The amount 5,000 is more than the due 3,000.']);
  });

  it('maps 400 field errors with case-insensitive field lookup', async () => {
    fetchMock.mockResolvedValue(
      jsonResponse(400, {
        status: 400,
        detail: 'One or more fields are invalid.',
        code: 'validation_failed',
        errors: { Name: ['Name is required.'], mobile: ['Bad mobile.'] },
      }),
    );
    const err: ApiError = await apiRequest<never>('/students', { method: 'POST', body: {} }).catch((e) => e as ApiError);
    expect(err.fieldError('name')).toBe('Name is required.');
    expect(err.fieldError('mobile')).toBe('Bad mobile.');
    expect(err.fieldError('discountPercent')).toBeUndefined();
  });

  it('shows the network message when the server is down', async () => {
    fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));
    const err = await apiRequest<never>('/branches').catch((e) => e as ApiError);
    expect(err).toBeInstanceOf(ApiError);
    expect(err.message).toBe('Cannot reach the server. Check that the backend is running, then try again.');
    expect(err.status).toBe(0);
  });

  it('uses a generic message for non problem-details failures', async () => {
    fetchMock.mockResolvedValue(new Response('<html>boom</html>', { status: 502 }));
    const err = await apiRequest<never>('/branches').catch((e) => e as ApiError);
    expect(err.message).toBe('Something went wrong (HTTP 502). Please try again.');
    expect(err.status).toBe(502);
  });

  it('uses the generic message when JSON has no detail', async () => {
    fetchMock.mockResolvedValue(jsonResponse(500, { foo: 1 }));
    const err = await apiRequest<never>('/branches').catch((e) => e as ApiError);
    expect(err.message).toBe('Something went wrong (HTTP 500). Please try again.');
  });
});
