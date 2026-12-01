import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * QueryBuilder: the data-driven tree renders typed rules, nested AND/OR groups are editable and
 * the optional SQL preview follows the active rules.
 */
test.describe("query builder", () => {
  test("edits rules in place and appends a new one", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "query-builder", "query-builder");

    const builder = firstPreviewBody(page).locator("[data-slot='query-builder']");
    await expect(builder).toHaveAttribute("role", "group");

    const rules = builder.locator("[data-slot='query-builder-rule']");
    await expect(rules).toHaveCount(2);
    await expect(rules.first()).toHaveAttribute("data-field", "status");
    await expect(page.locator("#query-builder-state")).toContainText("2 rule(s)");

    await rules.first().locator("[data-slot='query-builder-field']").selectOption("estimate");
    await expect(rules.first()).toHaveAttribute("data-field", "estimate");
    await expect(rules.first()).toHaveAttribute("data-operator", "eq");
    await expect(rules.first().locator("[data-slot='query-builder-value']")).toHaveValue("");

    await builder.locator("[data-slot='query-builder-add-rule']").click();
    await expect(rules).toHaveCount(3);
    await expect(page.locator("#query-builder-state")).toContainText("3 rule(s)");

    expect(errors).toEqual([]);
  });

  test("adds, combines and removes a nested group", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "query-builder", "query-builder");

    const builder = firstPreviewBody(page).locator("[data-slot='query-builder']");
    await builder.locator("[data-slot='query-builder-add-group']").first().click();

    const nested = builder.locator("[data-slot='query-builder-group'][data-depth='1']");
    await expect(nested).toBeVisible();
    await expect(nested).toHaveAttribute("data-combinator", "and");
    await expect(nested.locator("[data-slot='query-builder-rule']")).toHaveCount(1);
    await expect(nested.getByRole("button", { name: "Remove group" })).toBeVisible();

    await nested.locator("[data-slot='query-builder-combinator']").selectOption("or");
    await expect(nested).toHaveAttribute("data-combinator", "or");
    await expect(nested.locator("[data-slot='query-builder-connector']")).toHaveCount(0);

    await nested.getByRole("button", { name: "Remove group" }).click();
    await expect(builder.locator("[data-slot='query-builder-group'][data-depth='1']")).toHaveCount(0);
    await expect(page.locator("#query-builder-state")).toContainText("2 rule(s)");

    expect(errors).toEqual([]);
  });

  test("renders a parameterized SQL preview that follows edits", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "query-builder", "query-builder");

    const card = example(page, "SQL preview");
    const preview = card.locator("[data-slot='query-builder-sql']");

    await expect(preview.locator("[data-slot='query-builder-sql-code']")).toContainText("WHERE");
    await expect(preview.locator("[data-slot='query-builder-sql-code']")).toContainText("\"status\" IN ($1, $2)");
    await expect(preview.locator("[data-slot='query-builder-sql-code']")).toContainText("NOT (");
    await expect(preview.locator("[data-slot='query-builder-sql-parameters']")).toContainText("todo");
    await expect(preview.locator("[data-slot='query-builder-sql-dialect']")).toHaveText("Postgres");

    const builder = card.locator("[data-slot='query-builder']");
    await builder.locator("[data-slot='query-builder-operator']").first().selectOption("isEmpty");
    await expect(preview.locator("[data-slot='query-builder-sql-code']")).not.toContainText("\"status\" IN");
    await expect(preview.locator("[data-slot='query-builder-sql-parameters']")).not.toContainText("todo");

    expect(errors).toEqual([]);
  });
});
