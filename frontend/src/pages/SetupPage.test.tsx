import { describe, it, expect, afterEach, vi } from 'vitest';
import { screen, within, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { SetupPage } from './SetupPage';
import { renderApp, mockApi, ok, problem, deferred, DHAKA } from '../test/utils';

afterEach(() => vi.unstubAllGlobals());

const PROGRAM = {
  id: 1,
  name: 'Web Development - Spring 2027 Batch',
  courses: [
    { id: 1, programId: 1, name: 'Frontend', fee: 15000 },
    { id: 2, programId: 1, name: 'Backend', fee: 12500 },
  ],
};

describe('SetupPage branches', () => {
  it('lists branches with codes and creates a new one', async () => {
    const created = { id: 2, name: 'Chattogram', code: '102' };
    const api = mockApi({
      'GET /branches': ok([DHAKA]),
      'GET /programs': ok([]),
      'POST /branches': ok(created, 201),
    });
    renderApp(<SetupPage />);
    expect(await screen.findByText('Dhaka Main')).toBeInTheDocument();
    expect(screen.getByText('101')).toBeInTheDocument();
    await userEvent.type(screen.getByLabelText(/branch name/i), 'Chattogram');
    await userEvent.click(screen.getByRole('button', { name: /create branch/i }));
    await waitFor(() => expect(api.callsTo('POST /branches')).toHaveLength(1));
    expect(api.callsTo('POST /branches')[0].body).toEqual({ name: 'Chattogram' });
  });

  it('shows the server message and keeps the typed name on a duplicate', async () => {
    mockApi({
      'GET /branches': ok([DHAKA]),
      'GET /programs': ok([]),
      'POST /branches': problem(409, 'A branch with this name already exists.', 'duplicate_name'),
    });
    renderApp(<SetupPage />);
    await screen.findByText('Dhaka Main');
    await userEvent.type(screen.getByLabelText(/branch name/i), 'Dhaka Main');
    await userEvent.click(screen.getByRole('button', { name: /create branch/i }));
    expect(await screen.findByText('A branch with this name already exists.')).toBeInTheDocument();
    expect(screen.getByLabelText(/branch name/i)).toHaveValue('Dhaka Main');
  });

  it('double click creates the branch once (no confusing "already exists" error)', async () => {
    const d = deferred<{ status: number; body: unknown }>();
    const api = mockApi({ 'GET /branches': ok([DHAKA]), 'GET /programs': ok([]), 'POST /branches': () => d.promise });
    renderApp(<SetupPage />);
    await screen.findByText('Dhaka Main');
    await userEvent.type(screen.getByLabelText(/branch name/i), 'Chattogram');
    await userEvent.dblClick(screen.getByRole('button', { name: /create branch/i }));
    expect(api.callsTo('POST /branches')).toHaveLength(1);
    d.resolve({ status: 201, body: { id: 2, name: 'Chattogram', code: '102' } });
  });

  it('shows an empty state with no branches', async () => {
    mockApi({ 'GET /branches': ok([]), 'GET /programs': ok([]) });
    renderApp(<SetupPage />);
    expect(await screen.findByText(/no branches yet/i)).toBeInTheDocument();
    expect(await screen.findByText(/no programs yet/i)).toBeInTheDocument();
  });

  it('does not submit an empty branch name', async () => {
    const api = mockApi({ 'GET /branches': ok([]), 'GET /programs': ok([]) });
    renderApp(<SetupPage />);
    await screen.findByText(/no branches yet/i);
    await userEvent.click(screen.getByRole('button', { name: /create branch/i }));
    expect(screen.getByText(/enter a branch name/i)).toBeInTheDocument();
    expect(api.callsTo('POST /branches')).toHaveLength(0);
  });
});

describe('SetupPage programs', () => {
  it('lists programs with courses and current fees', async () => {
    mockApi({ 'GET /branches': ok([]), 'GET /programs': ok([PROGRAM]) });
    renderApp(<SetupPage />);
    expect(await screen.findByText(PROGRAM.name)).toBeInTheDocument();
    expect(screen.getByText('Frontend')).toBeInTheDocument();
    expect(screen.getByText('৳15,000')).toBeInTheDocument();
    expect(screen.getByText('৳12,500')).toBeInTheDocument();
  });

  it('creates a program with dynamic course rows', async () => {
    const api = mockApi({
      'GET /branches': ok([]),
      'GET /programs': ok([]),
      'POST /programs': ok(PROGRAM, 201),
    });
    renderApp(<SetupPage />);
    await screen.findByText(/no programs yet/i);
    await userEvent.type(screen.getByLabelText(/program name/i), 'Web Development - Spring 2027 Batch');
    await userEvent.type(screen.getByLabelText('Course 1 name'), 'Frontend');
    await userEvent.type(screen.getByLabelText('Course 1 fee'), '15000');
    await userEvent.click(screen.getByRole('button', { name: /add course/i }));
    await userEvent.type(screen.getByLabelText('Course 2 name'), 'Backend');
    await userEvent.type(screen.getByLabelText('Course 2 fee'), '12500');
    await userEvent.click(screen.getByRole('button', { name: /add course/i }));
    await userEvent.click(screen.getByRole('button', { name: 'Remove course 3' }));
    expect(screen.queryByLabelText('Course 3 name')).not.toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: /create program/i }));
    await waitFor(() => expect(api.callsTo('POST /programs')).toHaveLength(1));
    expect(api.callsTo('POST /programs')[0].body).toEqual({
      name: 'Web Development - Spring 2027 Batch',
      courses: [{ name: 'Frontend', fee: 15000 }, { name: 'Backend', fee: 12500 }],
    });
  });

  it('double click creates the program once', async () => {
    const d = deferred<{ status: number; body: unknown }>();
    const api = mockApi({ 'GET /branches': ok([]), 'GET /programs': ok([]), 'POST /programs': () => d.promise });
    renderApp(<SetupPage />);
    await screen.findByText(/no programs yet/i);
    await userEvent.type(screen.getByLabelText(/program name/i), 'Web Development - Spring 2027 Batch');
    await userEvent.type(screen.getByLabelText('Course 1 name'), 'Frontend');
    await userEvent.type(screen.getByLabelText('Course 1 fee'), '15000');
    await userEvent.dblClick(screen.getByRole('button', { name: /create program/i }));
    expect(api.callsTo('POST /programs')).toHaveLength(1);
    d.resolve({ status: 201, body: PROGRAM });
  });

  it('keeps at least one course row', async () => {
    mockApi({ 'GET /branches': ok([]), 'GET /programs': ok([]) });
    renderApp(<SetupPage />);
    await screen.findByText(/no programs yet/i);
    expect(screen.getByRole('button', { name: 'Remove course 1' })).toBeDisabled();
  });

  it('rejects a fraction fee in the browser and shows field errors from the server', async () => {
    const api = mockApi({
      'GET /branches': ok([]),
      'GET /programs': ok([]),
      'POST /programs': problem(400, 'Check the fields.', 'validation_failed', {
        'courses[0].name': ['Course name is required.'],
        name: ['Program name is required.'],
      }),
    });
    renderApp(<SetupPage />);
    await screen.findByText(/no programs yet/i);
    await userEvent.type(screen.getByLabelText(/program name/i), 'P');
    await userEvent.type(screen.getByLabelText('Course 1 name'), 'C');
    await userEvent.type(screen.getByLabelText('Course 1 fee'), '10.5');
    await userEvent.click(screen.getByRole('button', { name: /create program/i }));
    expect(screen.getByText(/fee must be a whole number/i)).toBeInTheDocument();
    expect(api.callsTo('POST /programs')).toHaveLength(0);
    await userEvent.clear(screen.getByLabelText('Course 1 fee'));
    await userEvent.type(screen.getByLabelText('Course 1 fee'), '100');
    await userEvent.click(screen.getByRole('button', { name: /create program/i }));
    expect(await screen.findByText('Program name is required.')).toBeInTheDocument();
    expect(screen.getByText('Course name is required.')).toBeInTheDocument();
  });

  it('changes a course fee inline with PATCH', async () => {
    const api = mockApi({
      'GET /branches': ok([]),
      'GET /programs': ok([PROGRAM]),
      'PATCH /courses/1': ok({ id: 1, programId: 1, name: 'Frontend', fee: 18000 }),
    });
    renderApp(<SetupPage />);
    await screen.findByText(PROGRAM.name);
    await userEvent.click(screen.getByRole('button', { name: 'Change fee for Frontend' }));
    const input = screen.getByLabelText('New fee for Frontend');
    expect(input).toHaveValue(15000);
    await userEvent.clear(input);
    await userEvent.type(input, '18000');
    await userEvent.click(screen.getByRole('button', { name: 'Save fee for Frontend' }));
    await waitFor(() => expect(api.callsTo('PATCH /courses/1')).toHaveLength(1));
    expect(api.callsTo('PATCH /courses/1')[0].body).toEqual({ fee: 18000 });
    await waitFor(() => expect(screen.queryByLabelText('New fee for Frontend')).not.toBeInTheDocument());
  });

  it('shows the error when a fee change fails', async () => {
    mockApi({
      'GET /branches': ok([]),
      'GET /programs': ok([PROGRAM]),
      'PATCH /courses/2': problem(404, 'Course not found.', 'not_found'),
    });
    renderApp(<SetupPage />);
    await screen.findByText(PROGRAM.name);
    await userEvent.click(screen.getByRole('button', { name: 'Change fee for Backend' }));
    await userEvent.click(screen.getByRole('button', { name: 'Save fee for Backend' }));
    const row = screen.getByText('Backend').closest('tr')!;
    expect(await within(row).findByText('Course not found.')).toBeInTheDocument();
  });
});
