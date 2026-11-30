import { expect, test, type Page } from "@playwright/test";
import { openDocs, watchErrors } from "./helpers";

/**
 * The Carousel and MessageScroller parity gaps: embla's options (loop seam, duration, dragFree,
 * skipSnaps, containScroll, autoplay) and the primitive's tail spacer, queued `scrollToMessage`,
 * prepend preservation and visibility store.
 *
 * The docs pages do not expose every option (they are public component parameters), so the module
 * is exercised directly in the browser against a fixture DOM. That is the real engine the
 * components import — same module, same geometry, real scrolling — without inventing demo markup.
 */

type CarouselFixture = {
  itemWidths: number[];
  viewportWidth: number;
  options: Record<string, unknown>;
  /** Adds the shadcn gap convention: a `padding-left` on each item and its negative track margin. */
  itemPaddingStart?: number;
};

const CAROUSEL_MODULE = "/_content/DB.Blazor.ShadcnUI/dp-carousel.js";
const MESSAGE_SCROLLER_MODULE = "/_content/DB.Blazor.ShadcnUI/dp-message-scroller.js";

/** Appends a real carousel fixture and binds the shipped module to it. */
async function installCarousel(page: Page, fixture: CarouselFixture): Promise<void> {
  await page.evaluate(
    async ({ itemWidths, viewportWidth, options, itemPaddingStart, moduleUrl }) => {
      const host = window as any;
      document.querySelectorAll("[data-e2e-fixture]").forEach((node) => node.remove());

      const root = document.createElement("div");
      root.setAttribute("data-slot", "carousel");
      root.setAttribute("data-e2e-fixture", "carousel");
      root.style.cssText =
        "position:fixed;top:0;left:0;z-index:99999;background:white;border:1px solid black";

      const viewport = document.createElement("div");
      viewport.setAttribute("data-slot", "carousel-content");
      viewport.style.cssText = `overflow:hidden;width:${viewportWidth}px`;

      const track = document.createElement("div");
      track.style.cssText = `display:flex${itemPaddingStart ? `;margin-left:-${itemPaddingStart}px` : ""}`;

      itemWidths.forEach((width, index) => {
        const item = document.createElement("div");
        item.setAttribute("data-slot", "carousel-item");
        item.style.cssText =
          `flex:0 0 ${width}px;height:40px${itemPaddingStart ? `;padding-left:${itemPaddingStart}px` : ""}`;
        item.textContent = String(index + 1);
        track.appendChild(item);
      });

      viewport.appendChild(track);
      root.appendChild(viewport);
      document.body.appendChild(root);

      const calls: any[][] = [];
      const dotnet = {
        invokeMethodAsync: (name: string, ...args: any[]) => {
          calls.push([name, ...args]);
          return Promise.resolve();
        },
      };

      const module = await import(moduleUrl);
      module.bindCarousel(viewport, dotnet, options);
      host.__carousel = { module, viewport, root, options, calls };
    },
    { ...fixture, moduleUrl: CAROUSEL_MODULE },
  );
}

/** Reads the last snapshot of one callback the module pushed to .NET. */
async function lastCarouselCall(page: Page, method: string): Promise<any[]> {
  return page.evaluate((name) => {
    const calls = (window as any).__carousel.calls as any[][];
    const matches = calls.filter((call) => call[0] === name);
    return matches[matches.length - 1] ?? [];
  }, method);
}

async function nextCarousel(page: Page): Promise<void> {
  await page.evaluate(() => {
    const fixture = (window as any).__carousel;
    fixture.module.scrollCarousel(fixture.viewport, "next", fixture.options);
  });
}

/** Appends a real message-scroller fixture and binds the shipped module to it. */
async function installMessageScroller(
  page: Page,
  options: Record<string, unknown>,
): Promise<void> {
  await page.evaluate(
    async ({ options, moduleUrl }) => {
      const host = window as any;
      document.querySelectorAll("[data-e2e-fixture]").forEach((node) => node.remove());

      const root = document.createElement("div");
      root.setAttribute("data-slot", "message-scroller");
      root.setAttribute("data-e2e-fixture", "message-scroller");
      root.setAttribute("data-autoscroll", "true");
      root.style.cssText =
        "position:fixed;top:0;left:0;width:240px;height:100px;z-index:99999;background:white";

      const viewport = document.createElement("div");
      viewport.setAttribute("data-slot", "message-scroller-viewport");
      viewport.style.cssText = "height:100px;overflow-y:auto;overflow-anchor:none";

      const content = document.createElement("div");
      content.setAttribute("data-slot", "message-scroller-content");

      for (let index = 1; index <= 4; index++) {
        const item = document.createElement("div");
        item.setAttribute("data-message-id", `m-${index}`);
        item.setAttribute("data-scroll-anchor", index === 1 || index === 3 ? "true" : "false");
        item.style.cssText = "height:60px";
        item.textContent = `Message ${index}`;
        content.appendChild(item);
      }

      const spacer = document.createElement("div");
      spacer.setAttribute("data-message-scroller-spacer", "");
      spacer.setAttribute("aria-hidden", "true");
      spacer.hidden = true;
      content.appendChild(spacer);

      viewport.appendChild(content);
      root.appendChild(viewport);
      document.body.appendChild(root);

      const calls: any[][] = [];
      const dotnet = {
        invokeMethodAsync: (name: string, ...args: any[]) => {
          calls.push([name, ...args]);
          return Promise.resolve();
        },
      };

      const module = await import(moduleUrl);
      module.bindMessageScroller(root, viewport, dotnet, options);
      host.__scroller = { module, root, viewport, content, spacer, calls };
    },
    { options, moduleUrl: MESSAGE_SCROLLER_MODULE },
  );
}

test.describe("carousel parity gaps", () => {
  test("loop clones a full set on both sides and recentres at the seam", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "carousel", "carousel");

    await installCarousel(page, {
      itemWidths: [300, 300, 300, 300],
      viewportWidth: 300,
      options: {
        orientation: "horizontal",
        align: "start",
        loop: true,
        slidesToScroll: 1,
        duration: 60,
        skipSnaps: true,
        containScroll: "trimSnaps",
        autoPlay: false,
      },
    });

    await page.waitForTimeout(200);

    const clones = await page.evaluate(() => {
      const fixture = (window as any).__carousel;
      return Array.from(fixture.viewport.querySelectorAll("[data-carousel-clone]")).map((clone: Element) => ({
        hidden: clone.getAttribute("aria-hidden"),
        inert: clone.hasAttribute("inert"),
      }));
    });
    // One full slide set before and one after the rendered four.
    expect(clones).toHaveLength(8);
    expect(clones.every((clone) => clone.hidden === "true" && clone.inert)).toBe(true);

    const snaps = await lastCarouselCall(page, "OnScrollSnaps");
    expect(snaps[1]).toEqual([0, 1, 2, 3]);

    for (let step = 0; step < 4; step++) {
      await nextCarousel(page);
      await page.waitForTimeout(250);
    }

    const state = await page.evaluate(() => {
      const fixture = (window as any).__carousel;
      return {
        scrollLeft: fixture.viewport.scrollLeft as number,
        itemCount: fixture.viewport.querySelectorAll("[data-slot='carousel-item']").length,
      };
    });

    // Four steps from slide 1 land on slide 1 again, back inside the real set.
    const last = await lastCarouselCall(page, "OnScrollState");
    expect(last[1]).toBe(0);
    expect(state.itemCount).toBe(12);
    expect(Math.abs(state.scrollLeft - 1200)).toBeLessThan(6);
    expect(errors).toEqual([]);
  });

  test("duration animates a programmatic scroll for the requested time", async ({ page }) => {
    await openDocs(page, "carousel", "carousel");

    await installCarousel(page, {
      itemWidths: [200, 200, 200],
      viewportWidth: 200,
      options: {
        orientation: "horizontal",
        align: "start",
        loop: false,
        slidesToScroll: 1,
        duration: 400,
        skipSnaps: true,
        containScroll: "trimSnaps",
      },
    });

    await page.waitForTimeout(100);

    // Read the offset in the same task that starts the animation: a separate evaluate may land on
    // the first animation frame and no longer see the starting position.
    const start = await page.evaluate(() => {
      const fixture = (window as any).__carousel;
      fixture.module.scrollCarouselTo(fixture.viewport, 2, fixture.options);
      return fixture.viewport.scrollLeft as number;
    });
    await page.waitForTimeout(120);
    const middle = await page.evaluate(() => (window as any).__carousel.viewport.scrollLeft as number);
    await page.waitForTimeout(400);
    const end = await page.evaluate(() => (window as any).__carousel.viewport.scrollLeft as number);

    expect(start).toBeLessThan(10);
    // The animation is still running at 120 ms, not the platform's instant jump.
    expect(middle).toBeGreaterThan(10);
    expect(middle).toBeLessThan(390);
    expect(Math.abs(end - 400)).toBeLessThan(2);
  });

  test("a padded slide (the shadcn gap) pages to its content edge, not its border box", async ({ page }) => {
    await openDocs(page, "carousel", "carousel");

    // The shadcn item carries the gap as `padding-left` (the track compensates with a negative
    // margin): the slide content must land flush with the viewport after a page step, not inset
    // by the gap and clipped at the opposite edge.
    await installCarousel(page, {
      itemWidths: [400, 400, 400],
      viewportWidth: 384,
      itemPaddingStart: 16,
      options: {
        orientation: "horizontal",
        align: "start",
        loop: false,
        slidesToScroll: 1,
        skipSnaps: true,
        dragFree: false,
        containScroll: "trimSnaps",
      },
    });

    await page.waitForTimeout(100);
    await nextCarousel(page);
    await page.waitForTimeout(600);

    const state = await page.evaluate(() => {
      const fixture = (window as any).__carousel;
      const items = Array.from(
        fixture.viewport.querySelectorAll("[data-slot='carousel-item']"),
      ) as HTMLElement[];
      const paddingLeft = parseFloat(getComputedStyle(items[1]).paddingLeft);
      return {
        scrollLeft: fixture.viewport.scrollLeft as number,
        contentLeft: items[1].getBoundingClientRect().left + paddingLeft,
        viewportLeft: fixture.viewport.getBoundingClientRect().left,
      };
    });

    expect(Math.abs(state.scrollLeft - 400)).toBeLessThan(2);
    expect(Math.abs(state.contentLeft - state.viewportLeft)).toBeLessThan(2);
  });

  test("autoplay advances, pauses on hover and stops on interaction", async ({ page }) => {
    await openDocs(page, "carousel", "carousel");

    await installCarousel(page, {
      itemWidths: [200, 200, 200],
      viewportWidth: 200,
      options: {
        orientation: "horizontal",
        align: "start",
        loop: true,
        slidesToScroll: 1,
        duration: 40,
        autoPlay: true,
        autoPlayDelay: 120,
        stopOnInteraction: true,
        stopOnMouseEnter: true,
      },
    });

    await page.waitForTimeout(500);

    // The carousel loops, so the *index* returns to 0 every few ticks; count the state pushes and
    // require a non-zero index to have been published at least once.
    const readIndices = () =>
      page.evaluate(() =>
        ((window as any).__carousel.calls as any[][])
          .filter((call) => call[0] === "OnScrollState")
          .map((call) => call[1] as number),
      );

    const advanced = await readIndices();
    expect(advanced.length).toBeGreaterThan(1);
    expect(advanced.some((index) => index !== 0)).toBe(true);

    // Hover pauses without stopping: no state push at all while paused (stopOnMouseEnter).
    await page.evaluate(() => {
      (window as any).__carousel.root.dispatchEvent(new PointerEvent("pointerenter"));
    });
    // Let a scroll that was already animating settle before sampling.
    await page.waitForTimeout(120);
    const pausedCount = (await readIndices()).length;
    await page.waitForTimeout(500);
    expect((await readIndices()).length).toBe(pausedCount);

    // Leaving resumes.
    await page.evaluate(() => {
      (window as any).__carousel.root.dispatchEvent(new PointerEvent("pointerleave"));
    });
    await page.waitForTimeout(500);
    expect((await readIndices()).length).toBeGreaterThan(pausedCount);

    // A deliberate gesture stops autoplay for good (stopOnInteraction).
    await page.evaluate(() => {
      (window as any).__carousel.root.dispatchEvent(new PointerEvent("pointerdown"));
    });
    await page.waitForTimeout(120);
    const stoppedCount = (await readIndices()).length;
    await page.waitForTimeout(600);
    expect((await readIndices()).length).toBe(stoppedCount);
  });

  test("containScroll trims or keeps clamped snap points", async ({ page }) => {
    await openDocs(page, "carousel", "carousel");

    // The 100 px middle slide shares its clamped `align: end` offset with the first one.
    const base = {
      orientation: "horizontal",
      align: "end",
      loop: false,
      slidesToScroll: 1,
      duration: 40,
    };

    await installCarousel(page, {
      itemWidths: [300, 100, 300],
      viewportWidth: 500,
      options: { ...base, containScroll: "trimSnaps" },
    });
    await page.waitForTimeout(200);
    expect((await lastCarouselCall(page, "OnScrollSnaps"))[1]).toEqual([0, 2]);

    await installCarousel(page, {
      itemWidths: [300, 100, 300],
      viewportWidth: 500,
      options: { ...base, containScroll: "keepSnaps" },
    });
    await page.waitForTimeout(200);
    expect((await lastCarouselCall(page, "OnScrollSnaps"))[1]).toEqual([0, 1, 2]);
  });

  test("RTL pages toward the inline end", async ({ page }) => {
    await openDocs(page, "carousel", "carousel");

    await installCarousel(page, {
      itemWidths: [200, 200, 200],
      viewportWidth: 200,
      options: {
        orientation: "horizontal",
        align: "start",
        loop: false,
        slidesToScroll: 1,
        duration: 60,
        skipSnaps: true,
        containScroll: "trimSnaps",
      },
    });

    await page.evaluate(() => {
      (window as any).__carousel.root.setAttribute("dir", "rtl");
    });
    await page.waitForTimeout(100);

    await nextCarousel(page);
    await page.waitForTimeout(300);

    const state = await page.evaluate(() => {
      const fixture = (window as any).__carousel;
      return {
        scrollLeft: fixture.viewport.scrollLeft as number,
        canPrev: (window as any).__carousel.calls
          .filter((call: any[]) => call[0] === "OnScrollState")
          .at(-1)?.[2] as boolean,
      };
    });

    // Chromium reports a negative offset in an RTL container: the inline end is -200.
    expect(state.scrollLeft).toBeLessThan(-150);
    expect(state.canPrev).toBe(true);
    expect((await lastCarouselCall(page, "OnScrollState"))[1]).toBe(1);
  });

  test("the docs carousel renders the slide contract and pages with the arrows", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "carousel", "carousel");

    const root = page.locator(".docs-article .docs-preview [data-slot='carousel']").first();
    await expect(root).toHaveAttribute("role", "region");
    await expect(root).toHaveAttribute("aria-roledescription", "carousel");

    const items = root.locator("[data-slot='carousel-item']");
    await expect(items.first()).toHaveAttribute("aria-roledescription", "slide");
    await expect(items.first()).toHaveClass(/snap-start/);

    const next = root.locator("button[data-slot='carousel-next']");
    const previous = root.locator("button[data-slot='carousel-previous']");
    await expect(previous).toBeDisabled();

    await next.click();
    await expect(previous).toBeEnabled();
    expect(errors).toEqual([]);
  });
});

test.describe("message scroller parity gaps", () => {
  test("reserves the tail spacer for an anchored jump", async ({ page }) => {
    await openDocs(page, "message-scroller", "message-scroller");

    await installMessageScroller(page, {
      defaultScrollPosition: "start",
      scrollEdgeThreshold: 8,
      scrollMargin: 0,
      scrollPreviousItemPeek: 0,
      trackVisibility: false,
    });
    await page.waitForTimeout(150);

    const result = await page.evaluate(() => {
      const fixture = (window as any).__scroller;
      fixture.module.scrollMessageScrollerToMessage(fixture.root, fixture.viewport, "m-4", {
        align: "start",
        behavior: "auto",
        scrollMargin: 0,
      });
      return {
        spacerHidden: fixture.spacer.hidden,
        spacerHeight: fixture.spacer.style.height,
        scrollTop: fixture.viewport.scrollTop,
      };
    });

    // Row 4 starts at 180 in a 100 px viewport with 240 px of content: 40 px of tail room.
    expect(result.spacerHidden).toBe(false);
    expect(result.spacerHeight).toBe("40px");
    expect(result.scrollTop).toBe(180);
  });

  test("queues scrollToMessage until the row mounts, then scrolls to it", async ({ page }) => {
    await openDocs(page, "message-scroller", "message-scroller");

    await installMessageScroller(page, {
      defaultScrollPosition: "start",
      scrollEdgeThreshold: 8,
      scrollMargin: 0,
      scrollPreviousItemPeek: 0,
      trackVisibility: false,
    });
    await page.waitForTimeout(150);

    const queued = await page.evaluate(() => {
      const fixture = (window as any).__scroller;
      fixture.module.scrollMessageScrollerToMessage(fixture.root, fixture.viewport, "m-late", {
        align: "start",
        behavior: "auto",
      });
      return fixture.viewport.scrollTop as number;
    });
    // The target does not exist yet: nothing moved.
    expect(queued).toBe(0);

    await page.evaluate(async () => {
      const fixture = (window as any).__scroller;
      const row = document.createElement("div");
      row.setAttribute("data-message-id", "m-late");
      row.setAttribute("data-scroll-anchor", "false");
      row.style.cssText = "height:60px";
      row.textContent = "Late message";
      fixture.content.insertBefore(row, fixture.spacer);
      await new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve)));
    });
    await page.waitForTimeout(150);

    const state = await page.evaluate(() => {
      const fixture = (window as any).__scroller;
      return {
        scrollTop: fixture.viewport.scrollTop as number,
        spacerHeight: fixture.spacer.style.height,
      };
    });

    // The fifth row starts at 240; the queue flushed on the content mutation.
    expect(state.scrollTop).toBe(240);
    expect(state.spacerHeight).toBe("40px");
  });

  test("preserves the first visible row when history is prepended", async ({ page }) => {
    await openDocs(page, "message-scroller", "message-scroller");

    await installMessageScroller(page, {
      defaultScrollPosition: "start",
      scrollEdgeThreshold: 8,
      scrollMargin: 0,
      scrollPreviousItemPeek: 0,
      trackVisibility: false,
    });
    await page.waitForTimeout(150);

    await page.evaluate(() => {
      const fixture = (window as any).__scroller;
      fixture.viewport.scrollTop = 60;
      fixture.viewport.dispatchEvent(new Event("scroll"));
    });
    await page.waitForTimeout(100);

    const anchorBefore = await page.evaluate(() => {
      const fixture = (window as any).__scroller;
      const viewportRect = fixture.viewport.getBoundingClientRect();
      const row = fixture.content.querySelector("[data-message-id='m-2']") as HTMLElement;
      return { top: row.getBoundingClientRect().top - viewportRect.top, scrollTop: fixture.viewport.scrollTop };
    });
    expect(anchorBefore.scrollTop).toBe(60);
    expect(Math.abs(anchorBefore.top)).toBeLessThan(2);

    await page.evaluate(async () => {
      const fixture = (window as any).__scroller;
      const row = document.createElement("div");
      row.setAttribute("data-message-id", "m-0");
      row.setAttribute("data-scroll-anchor", "true");
      row.style.cssText = "height:60px";
      row.textContent = "Older message";
      fixture.content.insertBefore(row, fixture.content.firstElementChild);
      await new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve)));
    });
    await page.waitForTimeout(150);

    const anchorAfter = await page.evaluate(() => {
      const fixture = (window as any).__scroller;
      const viewportRect = fixture.viewport.getBoundingClientRect();
      const row = fixture.content.querySelector("[data-message-id='m-2']") as HTMLElement;
      return { top: row.getBoundingClientRect().top - viewportRect.top, scrollTop: fixture.viewport.scrollTop };
    });

    // One 60 px row was added above: the scroll offset grew by exactly that row, so the reader's
    // row did not move.
    expect(anchorAfter.scrollTop).toBe(120);
    expect(Math.abs(anchorAfter.top)).toBeLessThan(2);
  });

  test("publishes the visibility snapshot and the current anchor", async ({ page }) => {
    await openDocs(page, "message-scroller", "message-scroller");

    await installMessageScroller(page, {
      defaultScrollPosition: "start",
      scrollEdgeThreshold: 8,
      scrollMargin: 0,
      scrollPreviousItemPeek: 0,
      trackVisibility: true,
    });
    await page.waitForTimeout(200);

    const initial = await page.evaluate(() => {
      const calls = (window as any).__scroller.calls as any[][];
      const matches = calls.filter((call) => call[0] === "OnVisibilityState");
      return matches[matches.length - 1];
    });
    expect(initial[1]).toBe("m-1");
    expect(initial[2]).toEqual(["m-1", "m-2"]);

    await page.evaluate(() => {
      const fixture = (window as any).__scroller;
      fixture.viewport.scrollTop = 120;
      fixture.viewport.dispatchEvent(new Event("scroll"));
    });
    await page.waitForTimeout(200);

    const scrolled = await page.evaluate(() => {
      const calls = (window as any).__scroller.calls as any[][];
      const matches = calls.filter((call) => call[0] === "OnVisibilityState");
      return matches[matches.length - 1];
    });
    expect(scrolled[1]).toBe("m-3");
    expect(scrolled[2]).toContain("m-3");
  });

  test("the docs scroller renders the tail spacer and keeps the button contract", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "message-scroller", "message-scroller");

    const root = page.locator(".docs-article .docs-preview [data-slot='message-scroller']").first();
    const viewport = root.locator("[data-slot='message-scroller-viewport']");
    await expect(viewport).toHaveAttribute("role", "region");
    await expect(viewport).toHaveAttribute("aria-label", "Messages");

    const content = root.locator("[data-slot='message-scroller-content']");
    await expect(content).toHaveAttribute("role", "log");
    await expect(content.locator("[data-message-scroller-spacer]")).toHaveCount(1);
    await expect(content.locator("[data-message-scroller-spacer]")).toHaveAttribute("hidden", "");

    const button = root.locator("[data-slot='message-scroller-button']");
    await expect(button).toHaveAttribute("data-active", "false");
    await expect(button).toHaveAttribute("data-direction", "end");

    // Wait for the module to bind (it is what writes `data-scrollable`): the demo loads with
    // InteractiveAuto, so the interactive instance can attach after the markup is painted.
    await expect(root).toHaveAttribute("data-scrollable", /start/);

    // Scrolling away from the live edge activates the scroll-to-end affordance. A real gesture
    // (wheel) releases follow immediately, exactly like the primitive's `userScrollIntent`.
    await viewport.evaluate((element) => {
      element.dispatchEvent(new WheelEvent("wheel", { deltaY: -120, bubbles: true }));
      (element as HTMLElement).scrollTop = 0;
      element.dispatchEvent(new Event("scroll"));
    });

    // The module mirrors the new snapshot synchronously; the button follows through Blazor.
    await expect(root).toHaveAttribute("data-scrollable", "end");
    await expect(button).toHaveAttribute("data-active", "true");

    expect(errors).toEqual([]);
  });
});
