import { expect, test } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * P1 #13 Cropper and #14 SignaturePad. The docs pages are the integration point: the cropper's
 * canvas module must lay out the crop overlay and controls, and the signature pad must turn a real
 * mouse drag into a bound value that the clear button removes again.
 */
test.describe("cropper and signature pad", () => {
  test("cropper renders the crop area and controls", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "cropper", "cropper");

    const cropper = firstPreviewBody(page).locator("[data-slot='cropper']").first();
    await expect(cropper).toBeVisible();

    const crop = cropper.locator("[data-slot='cropper-crop-area']").first();
    await expect(crop).toBeVisible();
    await expect(cropper.locator("[data-slot='cropper-grid']").first()).toBeVisible();
    await expect(cropper.locator("[data-slot='cropper-controls']").first()).toBeVisible();
    await expect(cropper.locator("[data-slot='cropper-zoom-in']")).toBeVisible();
    await expect(cropper.locator("[data-slot='cropper-rotate-right']")).toBeVisible();
    await expect(cropper.locator("[data-slot='cropper-image']")).toHaveCount(1);

    expect(errors).toEqual([]);
  });

  test("signature pad turns a mouse drag into a value", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "signature-pad", "signature-pad");

    const pad = firstPreviewBody(page).locator("[data-slot='signature-pad']").first();
    const canvas = pad.locator("[data-slot='signature-canvas']").first();
    await expect(canvas).toBeVisible();
    await expect(pad).toHaveAttribute("data-empty", "true");

    const box = await canvas.boundingBox();
    expect(box).not.toBeNull();
    if (!box) {
      return;
    }

    await page.mouse.move(box.x + box.width * 0.2, box.y + box.height * 0.6);
    await page.mouse.down();
    await page.mouse.move(box.x + box.width * 0.45, box.y + box.height * 0.35, { steps: 8 });
    await page.mouse.move(box.x + box.width * 0.7, box.y + box.height * 0.6, { steps: 8 });
    await page.mouse.up();

    await expect.poll(async () => pad.getAttribute("data-empty")).toBeNull();
    await expect(pad.locator("[data-slot='signature-clear']")).toBeEnabled();

    expect(errors).toEqual([]);
  });

  test("signature pad clears the drawn value", async ({ page }) => {
    await openDocs(page, "signature-pad", "signature-pad");

    const pad = firstPreviewBody(page).locator("[data-slot='signature-pad']").first();
    const canvas = pad.locator("[data-slot='signature-canvas']").first();
    const box = await canvas.boundingBox();
    expect(box).not.toBeNull();
    if (!box) {
      return;
    }

    await page.mouse.move(box.x + box.width * 0.25, box.y + box.height * 0.55);
    await page.mouse.down();
    await page.mouse.move(box.x + box.width * 0.7, box.y + box.height * 0.45, { steps: 10 });
    await page.mouse.up();
    await expect.poll(async () => pad.getAttribute("data-empty")).toBeNull();

    await pad.locator("[data-slot='signature-clear']").click();

    await expect(pad).toHaveAttribute("data-empty", "true");
    await expect(pad.locator("[data-slot='signature-clear']")).toBeDisabled();
  });
});
