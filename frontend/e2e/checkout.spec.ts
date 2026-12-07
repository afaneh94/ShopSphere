import { expect, test } from '@playwright/test';

const apiUrl = process.env['E2E_API_URL'] ?? 'http://localhost:5102/api/v1';

/**
 * login -> add to cart -> checkout -> order visible in "My orders".
 * A fresh customer is registered through the API first, so the test never depends on (or pollutes)
 * the demo accounts' carts and can be re-run against the same database.
 */
test('a customer can buy a product and see the order in their history', async ({ page, request }) => {
  const email = `e2e-${Date.now()}@shopsphere.test`;
  const password = 'E2e-Passw0rd!';
  const registered = await request.post(`${apiUrl}/auth/register`, { data: { email, password, fullName: 'E2E Shopper' } });
  expect(registered.ok(), await registered.text()).toBeTruthy();

  // Sign in through the UI.
  await page.goto('/login');
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/products/);

  // Add the first in-stock product to the cart.
  const addButton = page.getByRole('button', { name: /Add to cart/ }).and(page.locator(':enabled')).first();
  await addButton.click();
  await expect(page.getByLabel('Cart')).toContainText('1');

  // Checkout.
  await page.getByLabel('Cart').click();
  await page.getByRole('link', { name: 'Proceed to checkout' }).click();
  await page.getByLabel('Address').fill('1 Test Street');
  await page.getByLabel('City').fill('Amman');
  await page.getByLabel('Postal code').fill('11118');
  await page.getByLabel('Country').fill('Jordan');
  await page.getByRole('button', { name: 'Place order' }).click();

  await expect(page.getByRole('heading', { name: 'Thank you for your order!' })).toBeVisible();
  const orderNumber = (await page.locator('strong').first().innerText()).trim();
  expect(orderNumber).toMatch(/^SS-/);

  // The order shows up in the customer's history as Pending.
  await page.getByRole('link', { name: 'View my orders' }).click();
  await expect(page.getByRole('heading', { name: 'My orders' })).toBeVisible();
  await expect(page.getByText(orderNumber)).toBeVisible();
});
