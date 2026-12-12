#!/usr/bin/env node
// Fills an empty ledger with demo data: 3 branches, 3 programs, 18 students, 27 payments and 2 reversals.
// Everything goes through the public API, so the API itself works out every discount, total and
// receipt number, exactly as for a cashier. Payments are spread over the last 12 days.
//
//   node scripts/seed-demo.mjs                     (local API, http://localhost:8080)
//   node scripts/seed-demo.mjs https://your-api    (any other API address)
//
// It stops without changing anything if the ledger already has a branch, so it never adds a second copy.
// The names are common Bangladeshi names and the mobile numbers are made up.
import { randomUUID } from 'node:crypto';

const api = (process.argv[2] ?? process.env.API_BASE_URL ?? 'http://localhost:8080').replace(/\/+$/, '');

const BRANCHES = ['Dhanmondi, Dhaka', 'Mirpur, Dhaka', 'Agrabad, Chattogram'];

const PROGRAMS = [
  {
    name: 'Web Development - Spring 2027 Batch',
    courses: [['HTML & CSS', 8000], ['JavaScript', 12000], ['React', 15000], ['Node.js & Express', 15000]],
  },
  {
    name: 'Graphic Design - Spring 2027 Batch',
    courses: [['Adobe Photoshop', 9000], ['Adobe Illustrator', 9000], ['Figma UI Design', 12000]],
  },
  {
    name: 'Digital Marketing - Spring 2027 Batch',
    courses: [['Search Engine Optimization', 7000], ['Facebook & Google Ads', 10000], ['Content Writing', 6000]],
  },
];

// [name, mobile, branch, program, courses ('all' or course positions), discount %, payments]
// A payment: days = how many days ago (0 = now), share = part of the payable (or rest: true for the
// whole remaining due, or amount in taka), at = another branch taking the money, reverse = reason.
const STUDENTS = [
  ['Nusrat Jahan', '01711482650', 0, 0, 'all', 10, [{ days: 9, share: 0.5 }, { days: 2, rest: true }]],
  ['Tanvir Ahmed', '01819337402', 0, 0, [0, 1], 0, [{ days: 8, share: 0.4 }, { days: 0, amount: 4000 }]],
  ['Farhana Akter', '01915604218', 0, 1, 'all', 15, [{ days: 7, share: 0.3 }, { days: 1, share: 0.3 }]],
  ['Mahmudul Hasan', '01552718903', 0, 2, [0, 1], 5, [{ days: 0, amount: 5000 }]],
  ['Sadia Islam', '01677205184', 0, 0, [2, 3], 20, [{ days: 6, rest: true }]],
  ['Rakibul Islam', '01730916547', 0, 1, [0, 1], 0, [
    { days: 5, amount: 5000, reverse: 'Typed 5,000 by mistake: the student paid 500.' },
    { days: 5, amount: 500 },
    { days: 0, share: 0.25 },
  ]],
  ['Ayesha Siddika', '01812650379', 1, 2, 'all', 10, [{ days: 10, share: 0.5 }, { days: 3, rest: true }]],
  ['Arif Hossain', '01921473068', 1, 0, 'all', 12.5, [{ days: 9, share: 0.25 }, { days: 4, share: 0.25 }, { days: 0, share: 0.1 }]],
  ['Tasnim Rahman', '01558392716', 1, 1, [2], 0, [{ days: 6, share: 0.5 }]],
  ['Jannatul Ferdous', '01686514902', 1, 0, [0, 1, 2], 5, []],
  ['Sabbir Hossain', '01741268035', 1, 2, [0, 2], 0, [{ days: 4, rest: true }]],
  ['Lamia Haque', '01954806231', 1, 0, [0], 0, [{ days: 0, share: 0.5 }]],
  ['Mehedi Hasan', '01822907461', 2, 0, 'all', 15, [{ days: 11, share: 0.3 }, { days: 5, share: 0.3, at: 0 }]],
  ['Ishrat Jahan', '01916145738', 2, 1, 'all', 10, [{ days: 8, rest: true }]],
  ['Nafisa Tabassum', '01559830624', 2, 2, 'all', 0, [{ days: 7, share: 0.5 }, { days: 2, share: 0.2 }]],
  ['Rifat Chowdhury', '01672459183', 2, 0, [1, 2], 10, [{ days: 3, share: 0.5, reverse: 'The cheque was returned by the bank.' }]],
  ['Sumaiya Akter', '01788623517', 2, 1, [0, 2], 5, [{ days: 1, share: 0.6 }]],
  ['Fahim Uddin', '01833172946', 2, 2, [1], 0, [{ days: 0, rest: true }]],
];

const TIMES = ['10:15', '11:40', '12:30', '15:05', '16:20', '17:45'];

async function call(method, path, body) {
  const headers = { Accept: 'application/json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  // One key per operation: if a retry follows a lost response, the API still runs it only once.
  if (method !== 'GET') headers['Idempotency-Key'] = randomUUID();
  for (let attempt = 1; ; attempt++) {
    let res;
    try {
      res = await fetch(api + path, {
        method,
        headers,
        body: body === undefined ? undefined : JSON.stringify(body),
        signal: AbortSignal.timeout(120_000), // a free-plan API can take a minute to wake up
      });
    } catch (error) {
      if (attempt < 3) continue;
      throw error;
    }
    if (res.status >= 500 && attempt < 3) continue;
    const text = await res.text();
    if (!res.ok) throw new Error(`${method} ${path} failed (${res.status}): ${text}`);
    return text ? JSON.parse(text) : null;
  }
}

/** A Bangladesh-time date and time some days ago, like 2026-12-03T10:15. */
function bangladeshTime(daysAgo, time) {
  const d = new Date(Date.now() + 6 * 3_600_000); // the UTC getters now read Bangladesh time
  d.setUTCDate(d.getUTCDate() - daysAgo);
  return `${d.toISOString().slice(0, 10)}T${time}`;
}

const roundTo500 = (taka) => Math.max(500, Math.round(taka / 500) * 500);
const formatTaka = (n) => `${n.toLocaleString('en-US')} taka`;

const existing = await call('GET', '/branches');
if (existing.length > 0) {
  console.error(`${api} already has ${existing.length} branch(es); nothing was added. Seed only an empty ledger.`);
  process.exit(1);
}

const branches = [];
for (const name of BRANCHES) branches.push(await call('POST', '/branches', { name }));
console.log(`Branches: ${branches.map((b) => `${b.name} (${b.code})`).join(', ')}`);

const programs = [];
for (const p of PROGRAMS) {
  programs.push(await call('POST', '/programs', {
    name: p.name,
    courses: p.courses.map(([name, fee]) => ({ name, fee })),
  }));
}
console.log(`Programs: ${programs.map((p) => p.name).join(', ')}`);

const admitted = [];
for (const [name, mobile, branch, program, courses, discountPercent, payments] of STUDENTS) {
  const all = programs[program].courses;
  const courseIds = courses === 'all' ? all.map((c) => c.id) : courses.map((i) => all[i].id);
  const student = await call('POST', '/students', {
    name, mobile, branchId: branches[branch].id, programId: programs[program].id, courseIds, discountPercent,
  });
  admitted.push({ student, branch, payments, due: student.due });
}
console.log(`Students: ${admitted.length} admitted`);

// Oldest first, so receipt numbers go up with the date, as they would at a real counter.
const plan = admitted
  .flatMap((s) => s.payments.map((p, order) => ({ ...p, s, order })))
  .sort((a, b) => b.days - a.days || a.order - b.order);

let taken = 0;
const toReverse = [];
for (const [i, p] of plan.entries()) {
  const { s } = p;
  const amount = Math.min(
    s.due,
    p.rest ? s.due : p.amount ?? roundTo500(s.student.totalPayable * p.share),
  );
  if (amount <= 0) continue;
  const payment = await call('POST', `/students/${s.student.id}/payments`, {
    branchId: branches[p.at ?? s.branch].id,
    amount,
    ...(p.days > 0 && { receivedAt: bangladeshTime(p.days, TIMES[i % TIMES.length]) }),
  });
  s.due -= amount;
  taken++;
  if (p.reverse) toReverse.push({ payment, reason: p.reverse, s });
}
console.log(`Payments: ${taken} taken`);

for (const { payment, reason, s } of toReverse) {
  await call('POST', `/payments/${payment.id}/reversal`, { reason, branchId: branches[s.branch].id });
  console.log(`Reversed receipt ${payment.receiptNo} (${formatTaka(payment.amount)}): ${reason}`);
}

const students = await call('GET', '/students');
const sum = (key) => students.reduce((total, s) => total + s[key], 0);
console.log(`Done. Payable ${formatTaka(sum('totalPayable'))}, paid ${formatTaka(sum('totalPaid'))}, due ${formatTaka(sum('due'))}.`);
