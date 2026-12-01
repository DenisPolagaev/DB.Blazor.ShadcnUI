import { expect, test, type Page } from "@playwright/test";
import { waitForBlazor, waitForInteractive, watchErrors } from "./helpers";

/**
 * P1 #21–#24: Media Player, Live Waveform, Voice Input and Voice Picker.
 *
 * Browser media and speech APIs are environment-dependent: a headless browser may refuse the
 * microphone, have no speech voices, or block playback. Every test therefore accepts the explicit
 * unsupported/denied states the components render instead of assuming the API is available.
 */
async function openDocsIfAvailable(page: Page, slug: string, slot: string): Promise<boolean> {
  const response = await page.goto(`/docs/components/${slug}`, { waitUntil: "domcontentloaded" });
  expect(response?.status(), `docs page /${slug}`).toBeLessThan(400);

  const target = page.locator(`[data-slot="${slot}"]`).first();
  if ((await target.count()) === 0) {
    return false;
  }

  await expect(target).toBeVisible({ timeout: 20_000 });
  await waitForBlazor(page);
  await waitForInteractive(page);
  return true;
}

test.describe("P1 media and voice", () => {
  test("media player plays and pauses the audio sample", async ({ page }) => {
    if (!(await openDocsIfAvailable(page, "media-player", "media-player"))) {
      test.skip(true, "the media-player docs page is not registered yet");
      return;
    }

    const errors = watchErrors(page);
    const player = page.locator("[data-slot='media-player']").first();
    await expect(player).toHaveAttribute("data-kind", "audio");

    const play = player.locator("[data-slot='media-player-play']").first();
    await play.click();
    await expect.poll(async () => player.getAttribute("data-state"), { timeout: 10_000 })
      .toMatch(/playing|paused|error/);

    if ((await player.getAttribute("data-state")) === "error") {
      test.skip(true, "this browser cannot decode the generated WAV sample");
      return;
    }

    // The generated WAV is very short, so it can end between the assertion and the pause click.
    // Poll the real `aria-pressed` state and pause whenever the element reports playback, which is
    // race-free: an ended sample restarts on click and is paused on the next poll tick.
    await expect.poll(
      async () => {
        if ((await play.getAttribute("aria-pressed")) !== "true") {
          return "stopped";
        }

        await play.click({ force: true }).catch(() => undefined);
        return "playing";
      },
      { timeout: 15_000, intervals: [100] },
    ).toBe("stopped");

    expect(["idle", "paused"]).toContain(await player.getAttribute("data-state"));

    expect(errors).toEqual([]);
  });

  test("live waveform reports its support or permission state", async ({ page }) => {
    if (!(await openDocsIfAvailable(page, "live-waveform", "live-waveform"))) {
      test.skip(true, "the live-waveform docs page is not registered yet");
      return;
    }

    const errors = watchErrors(page);
    const root = page.locator("[data-slot='live-waveform']").first();
    const canvas = root.locator("[data-slot='live-waveform-canvas']").first();
    await expect(canvas).toBeVisible();

    await expect.poll(async () => root.getAttribute("data-supported"), { timeout: 10_000 })
      .toMatch(/true|false/);

    await root.locator("[data-slot='live-waveform-mic']").first().click();
    await expect.poll(async () => root.getAttribute("data-state"), { timeout: 15_000 })
      .toMatch(/recording|denied|error|unsupported|idle/);

    if ((await root.getAttribute("data-state")) === "recording") {
      await root.locator("[data-slot='live-waveform-mic']").first().click();
      await expect.poll(async () => root.getAttribute("data-state"), { timeout: 10_000 })
        .toMatch(/idle|unsupported/);
    }

    expect(errors).toEqual([]);
  });

  test("voice input stays usable when recognition is unsupported or denied", async ({ page }) => {
    if (!(await openDocsIfAvailable(page, "voice-input", "voice-input"))) {
      test.skip(true, "the voice-input docs page is not registered yet");
      return;
    }

    const errors = watchErrors(page);
    const root = page.locator("[data-slot='voice-input']").first();
    const transcript = root.locator("[data-slot='voice-input-transcript']").first();
    await expect(transcript).toBeVisible();
    await expect.poll(async () => root.getAttribute("data-supported"), { timeout: 10_000 })
      .toMatch(/true|false/);

    await root.locator("[data-slot='voice-input-button']").first().click();
    try {
      await expect.poll(async () => {
        const listening = await root.getAttribute("data-listening");
        const error = await root.getAttribute("data-error");
        const state = await root.getAttribute("data-state");
        return listening === "true" || error === "true" || state === "error" || state === "unsupported";
      }, { timeout: 5_000 }).toBe(true);
    } catch {
      // A permission prompt can outlive the test in a headless browser; the transcript slot is
      // still the stable, usable surface.
    }

    const listening = await root.getAttribute("data-listening");
    if (listening === "true") {
      await root.locator("[data-slot='voice-input-button']").first().click();
      await expect.poll(async () => root.getAttribute("data-listening"), { timeout: 10_000 })
        .not.toBe("true");
    }

    await expect(transcript).toBeVisible();
    expect(errors).toEqual([]);
  });

  test("voice picker lists voices and offers a preview", async ({ page }) => {
    if (!(await openDocsIfAvailable(page, "voice-picker", "voice-picker"))) {
      test.skip(true, "the voice-picker docs page is not registered yet");
      return;
    }

    const errors = watchErrors(page);
    const picker = page.locator("[data-slot='voice-picker']").first();
    const trigger = picker.locator("[data-slot='voice-picker-trigger']").first();
    await trigger.click();
    await expect(trigger).toHaveAttribute("aria-expanded", "true");
    await expect(picker.locator("[data-slot='voice-picker-list']").first()).toBeVisible();

    const items = picker.locator("[data-slot='voice-picker-item']");
    const count = await items.count();
    if (count === 0) {
      await expect(picker.locator("[data-slot='voice-picker-empty']").first()).toBeVisible();
      expect(errors).toEqual([]);
      return;
    }

    const previews = picker.locator("[data-slot='voice-picker-preview']");
    if ((await previews.count()) > 0) {
      await previews.first().click();
      // The preview either starts speaking or reports that the API is unavailable; the picker
      // must stay open and keep working in both cases.
      await expect(trigger).toHaveAttribute("aria-expanded", "true");
    }

    expect(errors).toEqual([]);
  });
});
