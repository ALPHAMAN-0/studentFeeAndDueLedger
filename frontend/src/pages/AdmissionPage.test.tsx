import { describe, it, expect, afterEach, vi } from 'vitest';
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { AdmissionPage } from './AdmissionPage';
import { renderApp, mockApi, ok, problem, deferred, DHAKA, BRANCH_KEY } from '../test/utils';

afterEach(() => vi.unstubAllGlobals());

const PROGRAMS = [
  {
    id: 1,
    name: 'Web Development - Spring 2027 Batch',
    courses: [
      { id: 1, programId: 1, name: 'Frontend', fee: 15000 },
      { id: 2, programId: 1, name: 'Backend', fee: 15000 },
    ],
  },
  { id: 2, name: 'Data Science', courses: [{ id: 3, programId: 2, name: 'Python', fee: 9000 }] },
];

const RESULT = {
  id: 7, name: 'Rahim Uddin', mobile: '01712345678', branch: DHAKA,
  program: { id: 1, name: PROGRAMS[0].name }, discountPercent: 15,
  totalPayable: 25500, totalPaid: 0, due: 25500, admittedAt: '2026-12-12T04:00:00Z',
  courses: [
    { courseId: 1, name: 'Frontend', fee: 15000, discount: 2250, payable: 12750 },
    { courseId: 2, name: 'Backend', fee: 15000, discount: 2250, payable: 12750 },
  ],
  totalFee: 30000, totalDiscount: 4500, payments: [],
};

function setup(extra: Parameters<typeof mockApi>[0] = {}) {
  localStorage.setItem(BRANCH_KEY, '1');
  return mockApi({ 'GET /branches': ok([DHAKA]), 'GET /programs': ok(PROGRAMS), ...extra });
}

async function fillForm() {
  await userEvent.type(await screen.findByLabelText(/student name/i), 'Rahim Uddin');
  await userEvent.type(screen.getByLabelText(/mobile/i), '01712345678');
  await userEvent.selectOptions(screen.getByLabelText(/program/i), '1');
  await userEvent.click(await screen.findByLabelText(/Frontend/));
  await userEvent.click(screen.getByLabelText(/Backend/));
  await userEvent.clear(screen.getByLabelText(/discount/i));
  await userEvent.type(screen.getByLabelText(/discount/i), '15');
}

describe('AdmissionPage', () => {
  it('shows course checkboxes with current fees for the chosen program only', async () => {
    setup();
    renderApp(<AdmissionPage />);
    await userEvent.selectOptions(await screen.findByLabelText(/program/i), '1');
    expect(screen.getByLabelText('Frontend - ৳15,000')).toBeInTheDocument();
    expect(screen.queryByLabelText(/Python/)).not.toBeInTheDocument();
  });

  it('sends the admission with branchId and Idempotency-Key and shows the server breakdown', async () => {
    const api = setup({ 'POST /students': ok(RESULT, 201) });
    renderApp(<AdmissionPage />);
    await fillForm();
    await userEvent.click(screen.getByRole('button', { name: /save/i }));
    const result = await screen.findByRole('region', { name: /admission result/i });
    const call = api.callsTo('POST /students')[0];
    expect(call.body).toEqual({
      name: 'Rahim Uddin', mobile: '01712345678', branchId: 1, programId: 1, courseIds: [1, 2], discountPercent: 15,
    });
    expect(call.headers['Idempotency-Key']).toBeTruthy();
    expect(within(result).getAllByText('৳12,750')).toHaveLength(2);
    expect(within(result).getByText('Total fee: ৳30,000')).toBeInTheDocument();
    expect(within(result).getByText('Total discount: ৳4,500')).toBeInTheDocument();
    expect(within(result).getByText('Total payable: ৳25,500')).toBeInTheDocument();
    expect(within(result).getByRole('link', { name: /rahim uddin/i })).toHaveAttribute('href', '/students/7');
  });

  it('shows field errors under the matching inputs and keeps the input', async () => {
    setup({
      'POST /students': problem(400, 'Please fix the highlighted fields.', 'validation_failed', {
        mobile: ['Enter a valid Bangladesh mobile number.'],
        name: ['Name is required.'],
      }),
    });
    renderApp(<AdmissionPage />);
    await fillForm();
    await userEvent.click(screen.getByRole('button', { name: /save/i }));
    expect(await screen.findByText('Enter a valid Bangladesh mobile number.')).toBeInTheDocument();
    expect(screen.getByText('Name is required.')).toBeInTheDocument();
    expect(screen.getByText('Please fix the highlighted fields.')).toBeInTheDocument();
    expect(screen.getByLabelText(/mobile/i)).toHaveValue('01712345678');
    expect(screen.getByLabelText(/Frontend/)).toBeChecked();
  });

  it('double click sends one request, disables Save while pending', async () => {
    const d = deferred<{ status: number; body: unknown }>();
    const api = setup({ 'POST /students': () => d.promise });
    renderApp(<AdmissionPage />);
    await fillForm();
    const save = screen.getByRole('button', { name: /save/i });
    await userEvent.dblClick(save);
    expect(api.callsTo('POST /students')).toHaveLength(1);
    expect(screen.getByRole('button', { name: /saving/i })).toBeDisabled();
    expect(screen.getByLabelText(/student name/i)).toBeDisabled(); // no edit can change the key mid-request
    expect(screen.getByLabelText(/discount/i)).toBeDisabled();
    d.resolve({ status: 201, body: RESULT });
    await screen.findByRole('region', { name: /admission result/i });
  });

  it('reuses the same key on retry after an error, new key after an edit', async () => {
    let n = 0;
    const api = setup({
      'POST /students': () => (++n <= 2 ? problem(500, 'Server error.', 'internal_error') : ok(RESULT, 201)),
    });
    renderApp(<AdmissionPage />);
    await fillForm();
    await userEvent.click(screen.getByRole('button', { name: /save/i }));
    await screen.findByText('Server error.');
    await userEvent.click(screen.getByRole('button', { name: /save/i }));
    await waitFor(() => expect(api.callsTo('POST /students')).toHaveLength(2));
    const [a, b] = api.callsTo('POST /students');
    expect(a.headers['Idempotency-Key']).toBe(b.headers['Idempotency-Key']);
    await userEvent.type(screen.getByLabelText(/student name/i), 'x');
    await userEvent.click(screen.getByRole('button', { name: /save/i }));
    await waitFor(() => expect(api.callsTo('POST /students')).toHaveLength(3));
    expect(api.callsTo('POST /students')[2].headers['Idempotency-Key']).not.toBe(a.headers['Idempotency-Key']);
  });

  it('blocks saving without a branch and tells the user why', async () => {
    mockApi({ 'GET /branches': ok([DHAKA]), 'GET /programs': ok(PROGRAMS) });
    renderApp(<AdmissionPage />);
    expect(await screen.findByText(/select your branch in the menu/i)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /save/i })).toBeDisabled();
  });

  it('validates the obvious mistakes in the browser', async () => {
    const api = setup();
    renderApp(<AdmissionPage />);
    await userEvent.type(await screen.findByLabelText(/student name/i), 'A');
    await userEvent.click(screen.getByRole('button', { name: /save/i }));
    expect(screen.getByText(/enter the mobile number/i)).toBeInTheDocument();
    expect(screen.getByText(/choose a program/i)).toBeInTheDocument();
    await userEvent.type(screen.getByLabelText(/mobile/i), '017');
    await userEvent.selectOptions(screen.getByLabelText(/program/i), '1');
    await userEvent.click(screen.getByRole('button', { name: /save/i }));
    expect(screen.getByText(/choose at least one course/i)).toBeInTheDocument();
    await userEvent.click(screen.getByLabelText(/Frontend/));
    await userEvent.clear(screen.getByLabelText(/discount/i));
    await userEvent.type(screen.getByLabelText(/discount/i), '101');
    await userEvent.click(screen.getByRole('button', { name: /save/i }));
    expect(screen.getByText(/discount must be between 0 and 100/i)).toBeInTheDocument();
    expect(api.callsTo('POST /students')).toHaveLength(0);
  });

  it('shows a plain message when programs cannot load', async () => {
    mockApi({ 'GET /branches': ok([DHAKA]) });
    renderApp(<AdmissionPage />);
    expect(await screen.findByText(/no mock for get \/programs/i)).toBeInTheDocument();
  });
});
