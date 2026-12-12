import { describe, it, expect, afterEach, vi } from 'vitest';
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { StudentDetailPage } from './StudentDetailPage';
import { BranchSelector } from '../components/BranchSelector';
import { renderApp, mockApi, ok, problem, deferred, DHAKA, CTG, BRANCH_KEY } from '../test/utils';
import { student, PAY1, PAY2_REVERSED } from '../test/fixtures';

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

function setup(extra: Parameters<typeof mockApi>[0] = {}, opts: { branch?: string | null; stu?: ReturnType<typeof student> } = {}) {
  if (opts.branch !== null) localStorage.setItem(BRANCH_KEY, opts.branch ?? '1');
  return mockApi({
    'GET /branches': ok([DHAKA, CTG]),
    'GET /students/5': ok(opts.stu ?? student()),
    ...extra,
  });
}
const view = () => renderApp(<StudentDetailPage />, { route: '/students/5', path: '/students/:id' });

describe('StudentDetailPage account', () => {
  it('shows student info, courses, totals and due prominently', async () => {
    setup();
    view();
    expect(await screen.findByRole('heading', { name: 'Rahim Uddin' })).toBeInTheDocument();
    expect(screen.getByText('01712345678')).toBeInTheDocument();
    expect(screen.getByText('Web Development - Spring 2027 Batch')).toBeInTheDocument();
    expect(screen.getByText(/admission branch/i).parentElement).toHaveTextContent('Dhaka Main (101)');
    expect(screen.getByText(/admitted at/i).parentElement).toHaveTextContent('12 Dec 2026, 10:00 am');
    expect(screen.getByText(/discount %/i).parentElement).toHaveTextContent('15%');
    expect(screen.getByTestId('total-payable')).toHaveTextContent('৳25,500');
    expect(screen.getByTestId('total-paid')).toHaveTextContent('৳10,000');
    expect(screen.getByTestId('due')).toHaveTextContent('৳15,500');
    expect(screen.getAllByText('Frontend').length).toBeGreaterThan(0);
  });

  it('shows payments in Dhaka time with status, and reversal details', async () => {
    setup();
    view();
    const active = (await screen.findByText('1010000001')).closest('tr')!;
    expect(within(active).getByText('৳10,000')).toBeInTheDocument();
    expect(within(active).getByText('12 Dec 2026, 10:30 am')).toBeInTheDocument();
    expect(within(active).getByText('Dhaka Main (101)')).toBeInTheDocument();
    expect(within(active).getByText('Active')).toBeInTheDocument();
    const reversed = screen.getByText('1020000001').closest('tr')!;
    expect(within(reversed).getByText(/Reversed/)).toBeInTheDocument();
    expect(within(reversed).getByText(/Wrong student/)).toBeInTheDocument();
    expect(within(reversed).getByText(/12 Dec 2026, 12:00 pm/)).toBeInTheDocument();
    expect(within(reversed).getByText(/Dhaka Main \(101\)/)).toBeInTheDocument();
    expect(within(reversed).queryByRole('button', { name: /reverse/i })).not.toBeInTheDocument();
    expect(within(active).getByRole('button', { name: /reverse/i })).toBeInTheDocument();
  });

  it('shows a not-found style error for an unknown student', async () => {
    mockApi({ 'GET /branches': ok([DHAKA]), 'GET /students/5': problem(404, 'Student not found.', 'not_found') });
    view();
    expect(await screen.findByText('Student not found.')).toBeInTheDocument();
  });
});

describe('Take payment form', () => {
  async function ready() {
    await screen.findByRole('heading', { name: 'Rahim Uddin' });
    await screen.findByText(/taking payment at/i);
  }
  const amount = () => screen.getByLabelText(/^amount/i);
  const takeBtn = () => screen.getByRole('button', { name: /^take payment$|saving payment/i });

  it('shows the branch the payment will be taken at', async () => {
    setup();
    view();
    await ready();
    expect(screen.getByText(/taking payment at/i)).toHaveTextContent('Taking payment at: Dhaka Main (101)');
  });

  it('sends branchId, amount and key, omits receivedAt when empty, then shows the receipt and refreshes', async () => {
    const api = setup({ 'POST /students/5/payments': ok({ ...PAY1, id: 99, receiptNo: '1010000002', amount: 3000 }, 201) });
    view();
    await ready();
    await userEvent.type(amount(), '3000');
    await userEvent.click(takeBtn());
    const done = await screen.findByRole('status');
    expect(done).toHaveTextContent('1010000002');
    expect(done).toHaveTextContent('৳3,000');
    const call = api.callsTo('POST /students/5/payments')[0];
    expect(call.body).toEqual({ branchId: 1, amount: 3000 });
    expect(call.headers['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
    await waitFor(() => expect(api.callsTo('GET /students/5').length).toBe(2));
    expect(amount()).toHaveValue(null);
  });

  it('sends receivedAt as Bangladesh time with +06:00 when filled', async () => {
    const api = setup({ 'POST /students/5/payments': ok(PAY1, 201) });
    view();
    await ready();
    await userEvent.type(amount(), '500');
    await userEvent.type(screen.getByLabelText(/received at/i), '2026-12-12T10:30');
    await userEvent.click(takeBtn());
    await screen.findByRole('status');
    expect(api.callsTo('POST /students/5/payments')[0].body).toEqual({
      branchId: 1, amount: 500, receivedAt: '2026-12-12T10:30:00+06:00',
    });
  });

  it('limits received-at to now in Bangladesh, not the computer clock', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-12-12T18:30:00Z')); // 13 Dec 00:30 in Dhaka, 12 Dec 13:30 in New York
    setup();
    view();
    await screen.findByText(/taking payment at/i);
    expect(screen.getByLabelText(/received at/i)).toHaveAttribute('max', '2026-12-13T00:30');
  });

  it('double click sends exactly one request and disables the button while pending', async () => {
    const d = deferred<{ status: number; body: unknown }>();
    const api = setup({ 'POST /students/5/payments': () => d.promise });
    view();
    await ready();
    await userEvent.type(amount(), '1000');
    await userEvent.dblClick(takeBtn());
    expect(api.callsTo('POST /students/5/payments')).toHaveLength(1);
    expect(takeBtn()).toBeDisabled();
    d.resolve({ status: 201, body: PAY1 });
    await screen.findByRole('status');
  });

  it('locks the inputs while a payment is being saved, so its key cannot change mid-request', async () => {
    const d = deferred<{ status: number; body: unknown }>();
    setup({ 'POST /students/5/payments': () => d.promise });
    view();
    await ready();
    await userEvent.type(amount(), '1000');
    await userEvent.click(takeBtn());
    expect(amount()).toBeDisabled();
    expect(screen.getByLabelText(/received at/i)).toBeDisabled();
    d.resolve({ status: 201, body: PAY1 });
    await screen.findByRole('status');
    expect(amount()).toBeEnabled();
  });

  it('reuses the same key when retried after an error, and a new key after success', async () => {
    let n = 0;
    const api = setup({
      'POST /students/5/payments': () => (++n === 1 ? problem(500, 'Server error, try again.', 'internal_error') : ok(PAY1, 201)),
    });
    view();
    await ready();
    await userEvent.type(amount(), '1000');
    await userEvent.click(takeBtn());
    expect(await screen.findByText('Server error, try again.')).toBeInTheDocument();
    expect(amount()).toHaveValue(1000);
    await userEvent.click(takeBtn());
    await screen.findByRole('status');
    await userEvent.type(amount(), '1000');
    await userEvent.click(takeBtn());
    await waitFor(() => expect(api.callsTo('POST /students/5/payments')).toHaveLength(3));
    const keys = api.callsTo('POST /students/5/payments').map((c) => c.headers['Idempotency-Key']);
    expect(keys[0]).toBe(keys[1]);
    expect(keys[2]).not.toBe(keys[1]);
  });

  it('uses a new key after the amount is edited following an error', async () => {
    const api = setup({ 'POST /students/5/payments': problem(500, 'Nope.', 'internal_error') });
    view();
    await ready();
    await userEvent.type(amount(), '1000');
    await userEvent.click(takeBtn());
    await screen.findByText('Nope.');
    await userEvent.type(amount(), '5');
    await userEvent.click(takeBtn());
    await waitFor(() => expect(api.callsTo('POST /students/5/payments')).toHaveLength(2));
    const keys = api.callsTo('POST /students/5/payments').map((c) => c.headers['Idempotency-Key']);
    expect(keys[0]).not.toBe(keys[1]);
  });

  it('shows the 422 amount_exceeds_due message from the server and keeps the input', async () => {
    setup({
      'POST /students/5/payments': problem(422, 'The amount 5,000 is more than the due 3,000.', 'amount_exceeds_due', {
        amount: ['The amount 5,000 is more than the due 3,000.'],
      }),
    });
    view();
    await ready();
    await userEvent.type(amount(), '5000');
    await userEvent.click(takeBtn());
    expect((await screen.findAllByText('The amount 5,000 is more than the due 3,000.')).length).toBeGreaterThan(0);
    expect(amount()).toHaveValue(5000);
  });

  it('validates empty, fractional, zero and over-due amounts in the browser', async () => {
    const api = setup();
    view();
    await ready();
    await userEvent.click(takeBtn());
    expect(screen.getByText(/enter the amount/i)).toBeInTheDocument();
    await userEvent.type(amount(), '10.5');
    await userEvent.click(takeBtn());
    expect(screen.getByText(/whole number/i)).toBeInTheDocument();
    await userEvent.clear(amount());
    await userEvent.type(amount(), '0');
    await userEvent.click(takeBtn());
    expect(screen.getByText(/more than 0/i)).toBeInTheDocument();
    await userEvent.clear(amount());
    await userEvent.type(amount(), '15501');
    await userEvent.click(takeBtn());
    expect(screen.getByText(/more than the due/i)).toBeInTheDocument();
    expect(api.callsTo('POST /students/5/payments')).toHaveLength(0);
  });

  it('is disabled with a clear message when no branch is selected', async () => {
    setup({}, { branch: null });
    view();
    await screen.findByRole('heading', { name: 'Rahim Uddin' });
    expect(await screen.findByText(/select your branch in the menu/i)).toBeInTheDocument();
    expect(takeBtn()).toBeDisabled();
  });

  it('is disabled with "Fully paid" when the due is 0', async () => {
    setup({}, { stu: student({ due: 0, totalPaid: 25500 }) });
    view();
    await screen.findByRole('heading', { name: 'Rahim Uddin' });
    expect(await screen.findByText(/fully paid/i)).toBeInTheDocument();
    expect(takeBtn()).toBeDisabled();
  });
});

describe('Reverse payment', () => {
  async function open() {
    await screen.findByRole('heading', { name: 'Rahim Uddin' });
    const row = (await screen.findByText('1010000001')).closest('tr')!;
    await userEvent.click(within(row).getByRole('button', { name: /^reverse/i }));
    return row;
  }
  const confirm = () => screen.getByRole('button', { name: /confirm reverse|reversing/i });

  it('cannot confirm without a reason', async () => {
    const api = setup();
    view();
    await open();
    expect(confirm()).toBeDisabled();
    await userEvent.type(screen.getByLabelText(/reason/i), '   ');
    expect(confirm()).toBeDisabled();
    await userEvent.click(confirm());
    expect(api.callsTo('POST /payments/11/reversal')).toHaveLength(0);
  });

  it('sends reason, branchId and key, and refreshes the student', async () => {
    const api = setup({
      'POST /payments/11/reversal': ok(
        { id: 3, paymentId: 11, reason: 'Wrong amount', reversedAt: '2026-12-12T06:00:00Z', branch: DHAKA, performedAtBranch: DHAKA }, 201),
    });
    view();
    await open();
    await userEvent.type(screen.getByLabelText(/reason/i), ' Wrong amount ');
    await userEvent.click(confirm());
    await waitFor(() => expect(api.callsTo('GET /students/5').length).toBe(2));
    const call = api.callsTo('POST /payments/11/reversal')[0];
    expect(call.body).toEqual({ reason: 'Wrong amount', branchId: 1 });
    expect(call.headers['Idempotency-Key']).toBeTruthy();
    await waitFor(() => expect(screen.queryByLabelText(/reason/i)).not.toBeInTheDocument());
  });

  it('locks the reason while the reversal is being saved', async () => {
    const d = deferred<{ status: number; body: unknown }>();
    setup({ 'POST /payments/11/reversal': () => d.promise });
    view();
    await open();
    await userEvent.type(screen.getByLabelText(/reason/i), 'Oops');
    await userEvent.click(confirm());
    expect(screen.getByLabelText(/reason/i)).toBeDisabled();
    d.resolve({ status: 201, body: {} });
  });

  it('uses a new key when the branch changes before a retry, so the server does not see a reused key', async () => {
    let n = 0;
    const api = setup({
      'POST /payments/11/reversal': () => (++n === 1 ? problem(500, 'Server error, try again.', 'internal_error') : ok({}, 201)),
    });
    renderApp(<><BranchSelector /><StudentDetailPage /></>, { route: '/students/5', path: '/students/:id' });
    await open();
    await userEvent.type(screen.getByLabelText(/reason/i), 'Oops');
    await userEvent.click(confirm());
    await screen.findByText('Server error, try again.');
    await userEvent.selectOptions(screen.getByRole('combobox', { name: /branch/i }), '2');
    await userEvent.click(confirm());
    await waitFor(() => expect(api.callsTo('POST /payments/11/reversal')).toHaveLength(2));
    const [first, second] = api.callsTo('POST /payments/11/reversal');
    expect(second.body).toEqual({ reason: 'Oops', branchId: 2 });
    expect(second.headers['Idempotency-Key']).not.toBe(first.headers['Idempotency-Key']);
  });

  it('double click sends one request', async () => {
    const d = deferred<{ status: number; body: unknown }>();
    const api = setup({ 'POST /payments/11/reversal': () => d.promise });
    view();
    await open();
    await userEvent.type(screen.getByLabelText(/reason/i), 'Oops');
    await userEvent.dblClick(confirm());
    expect(api.callsTo('POST /payments/11/reversal')).toHaveLength(1);
    expect(confirm()).toBeDisabled();
    d.resolve({ status: 201, body: {} });
  });

  it('shows the 409 message and keeps the reason, reusing the key on retry', async () => {
    const api = setup({
      'POST /payments/11/reversal': problem(409, 'This payment was already reversed.', 'payment_already_reversed'),
    });
    view();
    await open();
    await userEvent.type(screen.getByLabelText(/reason/i), 'Oops');
    await userEvent.click(confirm());
    expect(await screen.findByText('This payment was already reversed.')).toBeInTheDocument();
    expect(screen.getByLabelText(/reason/i)).toHaveValue('Oops');
    await userEvent.click(confirm());
    await waitFor(() => expect(api.callsTo('POST /payments/11/reversal')).toHaveLength(2));
    const [a, b] = api.callsTo('POST /payments/11/reversal');
    expect(a.headers['Idempotency-Key']).toBe(b.headers['Idempotency-Key']);
  });

  it('can be cancelled', async () => {
    setup();
    view();
    await open();
    await userEvent.click(screen.getByRole('button', { name: /cancel/i }));
    expect(screen.queryByLabelText(/reason/i)).not.toBeInTheDocument();
  });

  it('sends no branchId when no branch is selected', async () => {
    const api = setup({ 'POST /payments/11/reversal': ok({ id: 1 }, 201) }, { branch: null });
    view();
    await open();
    await userEvent.type(screen.getByLabelText(/reason/i), 'Oops');
    await userEvent.click(confirm());
    await waitFor(() => expect(api.callsTo('POST /payments/11/reversal')).toHaveLength(1));
    expect(api.callsTo('POST /payments/11/reversal')[0].body).toEqual({ reason: 'Oops' });
  });
});

void PAY2_REVERSED;
