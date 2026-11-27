import { expect, test } from "@playwright/test";
import { firstPreviewBody, openDocs, press, watchErrors } from "./helpers";

/**
 * Questionnaire gaps closed after the first port:
 * - the primitive's `data-current` / `data-total` / `data-first` / `data-last` root state;
 * - roving focus between the visible Previous / Skip / Next / Submit actions (ArrowLeft,
 *   ArrowRight, wrap-around, hidden and disabled actions skipped).
 *
 * The declarative `Items` collection and the disabled-action case have no demo surface yet; they
 * are pinned by `tests/DB.Blazor.ShadcnUI.Tests/QuestionnaireTests.cs`.
 */
test.describe("questionnaire gaps", () => {
  test("root state follows the active item", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "questionnaire", "questionnaire");

    const questionnaire = firstPreviewBody(page).locator("[data-slot='questionnaire']").first();

    await expect(questionnaire).toHaveAttribute("data-total", "3");
    await expect(questionnaire).toHaveAttribute("data-current", "1");
    await expect(questionnaire).toHaveAttribute("data-first", "");
    expect(await questionnaire.getAttribute("data-last")).toBeNull();

    await questionnaire
      .locator("[data-slot='questionnaire-choice']")
      .first()
      .locator("input")
      .check({ force: true });
    await questionnaire.locator("button[data-slot='questionnaire-next']").click();

    await expect(questionnaire).toHaveAttribute("data-current", "2");
    expect(await questionnaire.getAttribute("data-first")).toBeNull();
    expect(await questionnaire.getAttribute("data-last")).toBeNull();

    expect(errors).toEqual([]);
  });

  test("arrow keys rove focus across the visible actions and wrap", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "questionnaire", "questionnaire");

    const questionnaire = firstPreviewBody(page).locator("[data-slot='questionnaire']").first();
    const previous = questionnaire.locator("button[data-slot='questionnaire-previous']");
    const skip = questionnaire.locator("button[data-slot='questionnaire-skip']");
    const next = questionnaire.locator("button[data-slot='questionnaire-next']");
    const submit = questionnaire.locator("button[data-slot='questionnaire-submit']");

    // First item is required: only Next is visible, so there is nowhere to rove.
    await expect(next).toBeVisible();
    await next.focus();
    await press(page, "ArrowRight");
    await expect(next).toBeFocused();

    // The docs shell can leave the invisible overlay input under the sticky header after focus
    // moved to Next; a DOM click selects the choice regardless of hit-testing.
    await questionnaire
      .locator("[data-slot='questionnaire-choice']")
      .first()
      .locator("input")
      .evaluate((input: HTMLInputElement) => input.click());
    await next.click();

    // Second item is optional: Previous, Skip and Next are visible. The last focused action keeps
    // the roving tab stop (Next was focused on the first item).
    await expect(previous).toBeVisible();
    await expect(skip).toBeVisible();
    await expect(next).toBeVisible();
    await expect(next).toHaveAttribute("tabindex", "0");
    await expect(previous).toHaveAttribute("tabindex", "-1");
    await expect(skip).toHaveAttribute("tabindex", "-1");

    // ArrowRight from the last action wraps to the first one.
    await next.focus();
    await press(page, "ArrowRight");
    await expect(previous).toBeFocused();
    await expect(previous).toHaveAttribute("tabindex", "0");

    // Forward: Previous -> Skip -> Next.
    await press(page, "ArrowRight");
    await expect(skip).toBeFocused();
    await expect(skip).toHaveAttribute("tabindex", "0");

    await press(page, "ArrowRight");
    await expect(next).toBeFocused();

    // ArrowLeft from the first action wraps to the last one.
    await previous.focus();
    await press(page, "ArrowLeft");
    await expect(next).toBeFocused();
    await expect(next).toHaveAttribute("tabindex", "0");

    // Skipping the optional item lands on the last item: Skip and Next disappear, Submit shows.
    await skip.focus();
    await press(page, "ArrowLeft");
    await expect(previous).toBeFocused();

    await questionnaire.locator("button[data-slot='questionnaire-skip']").click();
    await expect(questionnaire).toHaveAttribute("data-current", "3");
    await expect(questionnaire).toHaveAttribute("data-last", "");
    await expect(submit).toBeVisible();
    await expect(next).toBeHidden();

    // The roving stop is the first visible action again; Submit is reachable from it.
    await expect(previous).toHaveAttribute("tabindex", "0");
    await previous.focus();
    await press(page, "ArrowRight");
    await expect(submit).toBeFocused();

    expect(errors).toEqual([]);
  });
});
