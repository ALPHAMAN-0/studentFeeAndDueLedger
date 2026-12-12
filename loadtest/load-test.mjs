#!/usr/bin/env node
// Load test for the Student Fee & Due Ledger API. Node 20+ (uses the built-in fetch); no packages needed.
//
//   node loadtest/load-test.mjs [--api http://localhost:8080] [--students 200] [--concurrency 50] [--duration 30]
//
// 1. Setup: two new branches, one program (fees 300,000 + 200,000), --students students at 10% discount.
// 2. Load: --concurrency workers send payments for --duration seconds to random students at random branches.
//    Some payments are sent twice with the same Idempotency-Key (a double click), some ask for more than the
//    due (must be 422), and about 1 in 10 successful payments is reversed.
// 3. Check: after the run, every rule the brief asks for must still hold. Exits 1 if any does not.

const args = Object.fromEntries(
  process.argv.slice(2).reduce((pairs, arg, i, all) => (arg.startsWith('--') ? [...pairs, [arg.slice(2), all[i + 1]]] : pairs), []),
);
const API = (args.api ?? process.env.API_BASE_URL ?? 'http://localhost:8080').replace(/\/$/, '');
const STUDENTS = Number(args.students ?? 200);
const CONCURRENCY = Number(args.concurrency ?? 50);
const DURATION_S = Number(args.duration ?? 30);

const tag = `Load ${new Date().toISOString().slice(0, 19)} ${Math.random().toString(36).slice(2, 6)}`;
const stats = new Map(); // operation -> { latencies: [], statuses: Map }

async function call(op, method, path, body, idempotencyKey) {
  const headers = { Accept: 'application/json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (idempotencyKey) headers['Idempotency-Key'] = idempotencyKey;
  const started = performance.now();
  let status = 0;
  let json = null;
  let replayed = false;
  try {
    const response = await fetch(API + path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
    status = response.status;
    replayed = response.headers.get('Idempotent-Replayed') === 'true';
    const text = await response.text();
    json = text ? JSON.parse(text) : null;
  } catch (error) {
    json = { error: String(error) };
  }
  const ms = performance.now() - started;
  const entry = stats.get(op) ?? { latencies: [], statuses: new Map() };
  entry.latencies.push(ms);
  entry.statuses.set(status, (entry.statuses.get(status) ?? 0) + 1);
  stats.set(op, entry);
  return { status, json, replayed };
}

async function must(op, method, path, body, expected) {
  const result = await call(op, method, path, body);
  if (result.status !== expected) throw new Error(`${method} ${path}: expected ${expected}, got ${result.status} ${JSON.stringify(result.json)}`);
  return result.json;
}

const pick = (items) => items[Math.floor(Math.random() * items.length)];
const percentile = (sorted, p) => sorted[Math.min(sorted.length - 1, Math.ceil((p / 100) * sorted.length) - 1)];

// ---- 1. Setup ----
console.log(`API ${API}: ${STUDENTS} students, ${CONCURRENCY} workers, ${DURATION_S} s`);
const branches = [
  await must('setup', 'POST', '/branches', { name: `${tag} A` }, 201),
  await must('setup', 'POST', '/branches', { name: `${tag} B` }, 201),
];
const program = await must('setup', 'POST', '/programs', { name: `${tag} Program`, courses: [{ name: 'Course 1', fee: 300000 }, { name: 'Course 2', fee: 200000 }] }, 201);
const students = [];
for (let i = 0; i < STUDENTS; i++) {
  const mobile = `017${String(10000000 + Math.floor(Math.random() * 89999999)).slice(0, 8)}`;
  students.push(
    await must('setup', 'POST', '/students', {
      name: `${tag} Student ${i + 1}`,
      mobile,
      branchId: branches[i % 2].id,
      programId: program.id,
      courseIds: program.courses.map((c) => c.id),
      discountPercent: 10,
    }, 201),
  );
}
stats.delete('setup');

// ---- 2. Load ----
const created = new Map(); // payment id -> payment
const reversed = new Set();
let doubleClicks = 0;
let doubleClickReplays = 0;
let overDueAttempts = 0;
const deadline = Date.now() + DURATION_S * 1000;

async function worker() {
  while (Date.now() < deadline) {
    const student = pick(students);
    const branch = pick(branches);
    const roll = Math.random();
    if (roll < 0.05) {
      overDueAttempts++;
      const r = await call('payment (over the due)', 'POST', `/students/${student.id}/payments`, { branchId: branch.id, amount: 9_000_000 });
      if (r.status !== 422) throw new Error(`over-due payment was ${r.status}, not 422`);
      continue;
    }

    const key = crypto.randomUUID();
    const body = { branchId: branch.id, amount: 100 + Math.floor(Math.random() * 2900) };
    const sends = roll < 0.15 ? 2 : 1; // a double click sends the same request twice, at the same time
    if (sends === 2) doubleClicks++;
    const results = await Promise.all(
      Array.from({ length: sends }, () => call('payment', 'POST', `/students/${student.id}/payments`, body, key)),
    );
    for (const r of results) {
      if (r.status === 201 && r.json?.id) {
        if (r.replayed) doubleClickReplays++;
        created.set(r.json.id, r.json);
      }
    }

    const paid = results.find((r) => r.status === 201);
    if (paid && Math.random() < 0.1 && !reversed.has(paid.json.id)) {
      const reversal = await call('reversal', 'POST', `/payments/${paid.json.id}/reversal`, { reason: 'Load test reversal', branchId: pick(branches).id }, crypto.randomUUID());
      if (reversal.status === 201) reversed.add(paid.json.id);
    }
  }
}

const started = performance.now();
await Promise.all(Array.from({ length: CONCURRENCY }, worker));
const elapsedS = (performance.now() - started) / 1000;

// ---- 3. Report ----
let total = 0;
const rows = [];
for (const [op, { latencies, statuses }] of stats) {
  total += latencies.length;
  const sorted = [...latencies].sort((a, b) => a - b);
  rows.push({
    operation: op,
    requests: latencies.length,
    statuses: [...statuses].map(([s, n]) => `${s}x${n}`).join(' '),
    'p50 ms': percentile(sorted, 50).toFixed(0),
    'p95 ms': percentile(sorted, 95).toFixed(0),
    'p99 ms': percentile(sorted, 99).toFixed(0),
    'max ms': sorted.at(-1).toFixed(0),
  });
}
console.table(rows);
console.log(`${total} requests in ${elapsedS.toFixed(1)} s = ${(total / elapsedS).toFixed(0)} requests/s`);
console.log(`${created.size} payments created, ${reversed.size} reversed, ${doubleClicks} double clicks (${doubleClickReplays} answered as replays), ${overDueAttempts} over-due attempts`);

// ---- 4. Check the rules ----
const failures = [];
const serverErrors = [...stats.values()].flatMap(({ statuses }) => [...statuses]).filter(([s]) => s >= 500 || s === 0);
if (serverErrors.length) failures.push(`server errors or failed requests: ${JSON.stringify(serverErrors)}`);

const receiptsByBranch = new Map();
let paymentsOnRecord = 0;
for (const s of students) {
  const account = await must('check', 'GET', `/students/${s.id}`, undefined, 200);
  const active = account.payments.filter((p) => !p.reversal).reduce((sum, p) => sum + p.amount, 0);
  if (account.totalPaid !== active) failures.push(`student ${s.id}: totalPaid ${account.totalPaid} but active payments sum to ${active}`);
  if (account.due !== account.totalPayable - account.totalPaid) failures.push(`student ${s.id}: due ${account.due} is not payable - paid`);
  if (account.due < 0) failures.push(`student ${s.id}: paid more than payable (due ${account.due})`);
  paymentsOnRecord += account.payments.length;
  for (const p of account.payments) {
    const code = p.receiptNo.slice(0, 3);
    receiptsByBranch.set(code, [...(receiptsByBranch.get(code) ?? []), Number(p.receiptNo.slice(3))]);
  }
}
if (paymentsOnRecord !== created.size) failures.push(`${created.size} payments were created but ${paymentsOnRecord} are on record (a double click made two?)`);
for (const [code, sequences] of receiptsByBranch) {
  const sorted = [...sequences].sort((a, b) => a - b);
  const gapless = sorted.every((n, i) => n === i + 1);
  if (!gapless) failures.push(`branch ${code}: receipt sequences are not 1..${sorted.length} with no gaps or duplicates`);
  else console.log(`branch ${code}: receipts ${code}0000001 to ${code}${String(sorted.length).padStart(7, '0')}, no gaps, no duplicates`);
}

if (failures.length) {
  console.error('FAILED:\n- ' + failures.join('\n- '));
  process.exit(1);
}
console.log('All checks passed: no overpayment, paid = sum of active payments, no duplicate payment from a double click, gapless receipt numbers, no 5xx.');
