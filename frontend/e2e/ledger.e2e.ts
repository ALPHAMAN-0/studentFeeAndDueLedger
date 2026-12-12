import { expect, test, type Page } from '@playwright/test';

const run = Date.now().toString(36);

async function selectBranch(page: Page, branchName: string) {
  const value = await page.locator('option', { hasText: branchName }).first().getAttribute('value');
  await page.getByLabel('Your branch').selectOption(value!);
}

test('a cashier sets up, admits, takes and reverses a payment, and sees it in the daily collection', async ({ page }) => {
  const branchName = `E2E Branch ${run}`;
  const programName = `E2E Program ${run}`;
  const studentName = `E2E Student ${run}`;

  // Setup: a branch and a program with two courses.
  await page.goto('/setup');
  await page.getByLabel('Branch name').fill(branchName);
  await page.getByRole('button', { name: 'Create branch' }).click();
  await expect(page.getByRole('cell', { name: branchName })).toBeVisible();

  await page.getByLabel('Program name').fill(programName);
  await page.getByLabel('Course 1 name').fill('Frontend');
  await page.getByLabel('Course 1 fee').fill('15000');
  await page.getByRole('button', { name: 'Add course' }).click();
  await page.getByLabel('Course 2 name').fill('Backend');
  await page.getByLabel('Course 2 fee').fill('15000');
  await page.getByRole('button', { name: 'Create program' }).click();
  await expect(page.getByText(programName)).toBeVisible();

  await selectBranch(page, branchName);

  // Admission at 15%: 30,000 fee, 4,500 discount, 25,500 payable.
  await page.getByRole('link', { name: 'Admission', exact: true }).click();
  await page.getByLabel('Student name').fill(studentName);
  await page.getByLabel('Mobile').fill('+880 1712-345678');
  await page.getByLabel('Program').selectOption({ label: programName });
  await page.getByRole('checkbox', { name: /Frontend/ }).check();
  await page.getByRole('checkbox', { name: /Backend/ }).check();
  await page.getByLabel('Discount %').fill('15');
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  const result = page.getByRole('region', { name: 'Admission result' });
  await expect(result).toContainText('৳25,500');
  await result.getByRole('link', { name: /open student page/ }).click();

  // The student's account: due, then a double-clicked payment that must be saved once.
  await expect(page.getByRole('heading', { name: studentName })).toBeVisible();
  await expect(page.getByText('01712345678')).toBeVisible();
  await expect(page.getByTestId('due')).toHaveText('৳25,500');
  await page.getByLabel('Amount (taka)').fill('5000');
  await page.getByRole('button', { name: 'Take payment', exact: true }).dblclick();
  const saved = page.getByRole('status');
  await expect(saved).toContainText('Payment saved. Receipt no.');
  const receiptNo = (await saved.locator('strong').first().textContent())!;
  expect(receiptNo).toMatch(/^\d{3}0000001$/);
  await expect(page.getByRole('button', { name: /^Reverse receipt/ })).toHaveCount(1); // the double click made one payment
  await expect(page.getByTestId('due')).toHaveText('৳20,500');

  // More than the due: a plain message, no payment.
  await page.getByLabel('Amount (taka)').fill('999999');
  await page.getByRole('button', { name: 'Take payment', exact: true }).click();
  await expect(page.getByRole('alert').filter({ hasText: /due/i }).first()).toBeVisible();
  await expect(page.getByRole('button', { name: /^Reverse receipt/ })).toHaveCount(1);

  // Reverse the payment: the due comes back and the payment stays on record as reversed.
  await page.getByRole('button', { name: `Reverse receipt ${receiptNo}` }).click();
  await page.getByLabel(`Reason for reversing receipt ${receiptNo}`).fill('Entered the wrong amount');
  await page.getByRole('button', { name: 'Confirm reverse' }).click();
  await expect(page.getByText('Reversed: Entered the wrong amount')).toBeVisible();
  await expect(page.getByTestId('due')).toHaveText('৳25,500');

  // Today's collection at the branch shows the payment and its reversal.
  await page.getByRole('link', { name: 'Daily collection', exact: true }).click();
  await expect(page.getByTestId('payment-count')).toHaveText('1');
  await expect(page.getByTestId('total-collected')).toHaveText('৳5,000');
  await expect(page.getByTestId('reversal-count')).toHaveText('1');
  await expect(page.getByTestId('total-reversed')).toHaveText('৳5,000');
  await expect(page.getByRole('cell', { name: receiptNo }).first()).toBeVisible();
});

test('shows a plain message, not a blank page, when the server cannot be reached', async ({ page }) => {
  // Every API call is a fetch; the page and its scripts are not. Works locally and against the live site.
  await page.route('**/*', (route) =>
    route.request().resourceType() === 'fetch' ? route.abort('connectionrefused') : route.continue(),
  );
  await page.goto('/students');

  await expect(page.getByText('Cannot reach the server', { exact: false }).first()).toBeVisible();
  await expect(page.getByRole('heading', { name: /Students/ })).toBeVisible();
});
