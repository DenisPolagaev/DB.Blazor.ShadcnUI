import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

/** File upload: native picker, queue rendering, removal, validation feedback and simulated progress. */
test.describe("file upload", () => {
  test("picks a file, shows it in the queue and removes it", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "file-upload", "file-upload");

    const body = firstPreviewBody(page);
    const input = body.locator("input[data-slot='file-upload-input']").first();
    await input.setInputFiles({
      name: "notes.txt",
      mimeType: "text/plain",
      buffer: Buffer.from("hello upload"),
    });

    const item = body.locator("[data-slot='file-upload-item']");
    await expect(item).toHaveCount(1);
    await expect(item).toContainText("notes.txt");
    await expect(item).toHaveAttribute("data-status", "pending");

    await item.locator("[data-slot='file-upload-item-remove']").click();
    await expect(body.locator("[data-slot='file-upload-item']")).toHaveCount(0);
    expect(errors).toEqual([]);
  });

  test("rejects a file outside the validation limits", async ({ page }) => {
    await openDocs(page, "file-upload", "file-upload");

    const body = example(page, "Validation Limits").locator(".docs-preview-body");
    const input = body.locator("input[data-slot='file-upload-input']").first();
    await input.setInputFiles({
      name: "notes.txt",
      mimeType: "text/plain",
      buffer: Buffer.from("not accepted"),
    });

    await expect(body).toContainText("is not an accepted file type");
    await expect(body.locator("[data-slot='file-upload-item']")).toHaveCount(0);
  });

  test("simulated handler drives the status to complete", async ({ page }) => {
    await openDocs(page, "file-upload", "file-upload");

    const body = example(page, "With Progress").locator(".docs-preview-body");
    const input = body.locator("input[data-slot='file-upload-input']").first();
    await input.setInputFiles({
      name: "report.pdf",
      mimeType: "application/pdf",
      buffer: Buffer.from("%PDF-1.4 simulated"),
    });

    const item = body.locator("[data-slot='file-upload-item']");
    await expect(item).toHaveCount(1);
    await expect(item).toContainText("report.pdf");
    await expect(item).toHaveAttribute("data-status", "complete", { timeout: 15_000 });
  });
});
