import { expect, test } from "@playwright/test";
import { waitForBlazor, watchErrors } from "./helpers";

/**
 * The documentation contract added with the API Reference pass: every component page ends in a
 * generated table of parameters/events (read from the shipped assembly), the table carries types,
 * defaults and prose, and the right-hand "On This Page" rail lists the rendered sections.
 */

const pages = [
  "button",
  "card",
  "select",
  "combobox",
  "cascader",
  "rating",
  "sidebar",
  "data-table",
  "chart",
  "dialog",
  "stepper",
  "validation",
  "icons",
];

for (const slug of pages) {
  test(`API Reference on /docs/components/${slug}`, async ({ page }) => {
    const errors = watchErrors(page);
    const response = await page.goto(`/docs/components/${slug}`, { waitUntil: "domcontentloaded" });
    expect(response?.status(), `docs page /${slug}`).toBeLessThan(400);
    await waitForBlazor(page);

    const section = page.locator("article.docs-api-article").last();
    await expect(section).toBeVisible();
    await expect(section.locator("#api-reference")).toHaveText("API Reference");

    // The root component heading, then one table per Parameters/Events group.
    await expect(section.locator("h3.docs-api-type").first()).toBeVisible();
    const table = section.locator("table.docs-api-table").first();
    await expect(table).toBeVisible();

    const headers = await table.locator("thead th").allTextContents();
    expect(headers.map((header) => header.trim())).toEqual(
      expect.arrayContaining(["Parameter", "Type", "Default", "Description"]),
    );

    // Every row names a member, a type and a description: that is what makes the table usable.
    const row = table.locator("tbody tr").first();
    await expect(row.locator("td").nth(0)).not.toBeEmpty();
    await expect(row.locator("td").nth(1)).not.toBeEmpty();
    await expect(row.locator("td").nth(3)).not.toBeEmpty();

    expect(errors, `runtime errors on ${slug}`).toEqual([]);
  });
}

test("On This Page rail lists the rendered sections", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 960 });
  const response = await page.goto("/docs/components/button", { waitUntil: "domcontentloaded" });
  expect(response?.status()).toBeLessThan(400);
  await waitForBlazor(page);

  const links = page.locator("#docs-rail-list a");
  await expect(links.first()).toBeVisible({ timeout: 15_000 });

  const labels = (await links.allTextContents()).map((label) => label.trim());
  expect(labels).toEqual(expect.arrayContaining(["Usage", "Examples", "API Reference"]));

  // Clicking a rail entry scrolls to the section.
  await page.locator('#docs-rail-list a[href="#api-reference"]').click();
  await expect(page.locator("#api-reference")).toBeInViewport();
});

test("A collapsible API part opens from its rail link", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 960 });
  await page.goto("/docs/components/card", { waitUntil: "domcontentloaded" });
  await waitForBlazor(page);

  const part = page.locator("details.docs-api-part").first();
  await expect(part).toBeVisible();
  await expect(part).not.toHaveAttribute("open", "");

  const id = await part.getAttribute("id");
  expect(id).toBeTruthy();
  const link = page.locator(`#docs-rail-list a[href="#${id}"]`);
  await expect(link).toBeVisible({ timeout: 15_000 });
  await link.click();
  await expect(part).toHaveAttribute("open", "");
});
