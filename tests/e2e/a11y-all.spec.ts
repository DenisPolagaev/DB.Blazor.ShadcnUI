import { readFileSync } from "node:fs";
import path from "node:path";
import AxeBuilder from "@axe-core/playwright";
import { expect, test, type Locator, type Page } from "@playwright/test";

/** The attribute the sweep stamps on the one element axe should scan. */
const A11Y_TARGET = "[data-a11y-target]";

/** One page's findings, grouped so a single failure lists every offending selector. */
interface Finding {
  id: string;
  nodes: string[];
}

// A finding is an audit result, not a flaky interaction: retrying it would re-run 120 navigations
// to reach the same conclusion. Traces/screenshots would only bloat the artifact of a page that
// axe already identifies by selector.
test.use({ screenshot: "off", trace: "off" });
test.describe.configure({ retries: 0 });

/**
 * Runs the critical-only axe scan against one marked subtree.
 *
 * The marker can disappear when the interactive renderer replaces a subtree while axe is walking
 * the DOM; `include` then matches nothing and axe throws. Re-marking once is enough to absorb that
 * race without paying for a full hydration wait on 120 pages.
 */
async function scanCritical(page: Page, scope: Locator): Promise<Finding[]> {
  for (let attempt = 0; attempt < 2; attempt++) {
    await scope.evaluate((element) => element.setAttribute("data-a11y-target", ""));
    try {
      const results = await new AxeBuilder({ page })
        .include(A11Y_TARGET)
        .options({ resultTypes: ["violations"] })
        .analyze();
      return results.violations
        .filter((violation) => violation.impact === "critical")
        .map((violation) => ({
          id: violation.id,
          nodes: violation.nodes.slice(0, 3).map((node) => node.target.join(" ")),
        }));
    } catch (error) {
      if (attempt === 1) {
        throw error;
      }
    }
  }

  return [];
}

/**
 * The full-catalogue structural sweep.
 *
 * `a11y.spec.ts` is the curated gate: it runs every axe rule — contrast included — on the
 * canonical first example of the components that carry the most ARIA. This sweep is the cheap net
 * underneath it: every component page the catalogue advertises gets its primary `.docs-preview`
 * scanned for **critical** axe failures only. Serious violations stay with the curated list, so a
 * component that needs a real fix is reported once, on the page that owns it, instead of once per
 * example — and so the sweep stays fast enough to run on every push.
 *
 * Critical-only is not a blanket exemption: no rule is disabled. `a11y.spec.ts` still runs every
 * rule on 13 representative pages, so a structural bug shared with those pages is caught there.
 */
test("every catalogued component page is free of critical axe violations", async ({ page }, testInfo) => {
  // ~120 navigations plus one axe run each; serial (one worker) keeps the demo's circuit count
  // flat, and the generous ceiling still fails loudly if the sweep hangs.
  test.setTimeout(15 * 60_000);

  const catalogFile = path.resolve(testInfo.config.rootDir, "..", "..", "mcp", "catalog.json");
  const catalog = JSON.parse(readFileSync(catalogFile, "utf8")) as {
    components: ReadonlyArray<{ slug: string }>;
  };
  const slugs = catalog.components.map((component) => component.slug);
  expect(slugs.length, `${catalogFile} lists no components`).toBeGreaterThan(100);

  const failures: string[] = [];
  const scanned: string[] = [];

  for (const slug of slugs) {
    try {
      const response = await page.goto(`/docs/components/${slug}`, { waitUntil: "domcontentloaded" });
      if (!response || response.status() >= 400) {
        failures.push(`${slug}: HTTP ${response?.status() ?? "no response"}`);
        continue;
      }

      // A catalogued slug must have a real page; `ComponentDoc` answers an unknown slug with 200
      // and a "Not found" article, which would otherwise pass the sweep silently.
      if ((await page.locator("h1.docs-title", { hasText: "Not found" }).count()) > 0) {
        failures.push(`${slug}: the docs route rendered "Not found"`);
        continue;
      }

      // Every component page renders its primary example inside `.docs-preview`; the article is
      // only a fallback for a page that composes guides instead of examples.
      let scope = page.locator(".docs-preview").first();
      if ((await scope.count()) === 0) {
        scope = page.locator(".docs-article").first();
      }
      if ((await scope.count()) === 0) {
        failures.push(`${slug}: no .docs-preview or .docs-article to scan`);
        continue;
      }
      await scope.waitFor({ state: "visible", timeout: 20_000 });

      const critical = await scanCritical(page, scope);
      scanned.push(slug);
      if (critical.length > 0) {
        failures.push(`${slug}: ${JSON.stringify(critical)}`);
      }
    } catch (error) {
      // One broken page must not hide the other 119 results.
      failures.push(`${slug}: ${error instanceof Error ? error.message : String(error)}`);
    }
  }

  expect(
    failures,
    `${failures.length} of ${slugs.length} component pages failed (${scanned.length} scanned):\n${failures.join("\n")}`,
  ).toEqual([]);
});
