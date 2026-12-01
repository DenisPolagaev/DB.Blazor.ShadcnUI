import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

test.describe("event calendar", () => {
  test("renders the month grid and its appointments", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "event-calendar", "event-calendar");

    const root = firstPreviewBody(page).locator("[data-slot='event-calendar']").first();
    await expect(root).toHaveAttribute("data-view", "month");
    await expect(root.locator("[data-slot='event-calendar-toolbar']")).toContainText("December 2026");
    await expect(root.locator("[data-slot='event-calendar-appointment']")).toHaveCount(4);
    await expect(root.locator("[data-slot='event-calendar-appointment'][data-id='standup']")).toContainText(
      "Standup",
    );
    await expect(
      root.locator("[data-slot='event-calendar-appointment'][data-id='launch']"),
    ).toHaveAttribute("data-all-day", "true");

    expect(errors).toEqual([]);
  });

  test("switches to the week and agenda views from the toolbar", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "event-calendar", "event-calendar");

    const week = example(page, "Week").locator("[data-slot='event-calendar']").first();
    await expect(week).toHaveAttribute("data-view", "week");
    await expect(week.locator("[data-slot='event-calendar-day-column']")).toHaveCount(7);
    await expect(week.locator("[data-slot='event-calendar-allday']")).toHaveCount(7);

    await week.locator("button[data-view='day']").click();
    await expect(week).toHaveAttribute("data-view", "day");
    await expect(week.locator("[data-slot='event-calendar-day-column']")).toHaveCount(1);

    const agenda = example(page, "Agenda").locator("[data-slot='event-calendar-agenda']").first();
    await expect(agenda).toBeVisible();
    await expect(agenda.locator("[data-slot='event-calendar-agenda-day']")).toHaveCount(3);

    expect(errors).toEqual([]);
  });

  test("clicking an appointment keeps the calendar on the page", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "event-calendar", "event-calendar");

    const appointment = firstPreviewBody(page)
      .locator("[data-slot='event-calendar-appointment'][data-id='design-review']")
      .first();
    await appointment.click();
    await expect(appointment).toBeVisible();
    await expect(firstPreviewBody(page).locator("[data-slot='event-calendar']")).toHaveAttribute(
      "data-view",
      "month",
    );
    expect(errors).toEqual([]);
  });
});
