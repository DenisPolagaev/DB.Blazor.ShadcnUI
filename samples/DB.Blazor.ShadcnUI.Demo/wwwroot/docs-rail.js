// The docs "On This Page" rail.
//
// ui.shadcn.com builds its table of contents from the MDX headings at compile time. The demo pages
// are Razor components, so this module reads the rendered article instead: every h2/h3 in the
// article, plus the summary row of each collapsible API part. It re-runs whenever Blazor replaces
// the page, and highlights the heading currently in view.

(() => {
  const railId = "docs-rail-list";
  let observer = null;
  let frame = 0;
  let signature = "";

  const slug = (text) =>
    text
      .trim()
      .toLowerCase()
      .replace(/[^\p{L}\p{N}]+/gu, "-")
      .replace(/^-+|-+$/g, "") || "section";

  function assignId(element, used) {
    if (element.id) {
      used.add(element.id);
      return element.id;
    }

    const base = slug(element.textContent);
    let id = base;
    let index = 2;
    while (used.has(id)) {
      id = `${base}-${index++}`;
    }
    element.id = id;
    used.add(id);
    return id;
  }

  function collect() {
    const main = document.querySelector("main");
    if (!main) {
      return [];
    }

    const used = new Set([...main.querySelectorAll("[id]")].map((element) => element.id));
    const entries = [];
    const nodes = main.querySelectorAll("article h2, article h3, article .docs-api-part > summary");
    for (const node of nodes) {
      if (node.matches(".docs-api-part > summary")) {
        const details = node.parentElement;
        const id = assignId(details, used);
        const name = node.querySelector(".docs-api-part-name") ?? node;
        entries.push({ element: details, id, text: name.textContent, level: 3, details: true });
        continue;
      }

      const id = assignId(node, used);
      entries.push({ element: node, id, text: node.textContent, level: node.tagName === "H2" ? 2 : 3, details: false });
    }

    return entries;
  }

  function build() {
    const list = document.getElementById(railId);
    if (!list) {
      return;
    }

    const entries = collect();
    if (entries.length === 0) {
      list.replaceChildren();
      signature = "";
      return;
    }

    // `collect` assigns ids (a DOM write) and this module observes the DOM: rebuilding the list
    // unconditionally would feed its own mutations back into the observer forever. The signature
    // is the stable part — the page, the anchors and their labels — so a no-op render costs one
    // string compare.
    const next = `${location.pathname}\n${entries.map((entry) => `${entry.id}|${entry.text}`).join("\n")}`;
    // The child count catches a Blazor re-render that replaced the (static) list with a fresh,
    // empty one while the headings stayed identical.
    if (next === signature && list.children.length === entries.length) {
      return;
    }
    signature = next;
    list.replaceChildren();

    for (const entry of entries) {
      const item = document.createElement("li");
      if (entry.level === 3) {
        item.className = "is-sub";
      }

      const link = document.createElement("a");
      link.href = `#${entry.id}`;
      link.textContent = entry.text.replace(/\s+/g, " ").trim();
      link.dataset.target = entry.id;
      link.addEventListener("click", (event) => {
        // `<base href="/">` makes a bare `#hash` href resolve against the document root, so the
        // browser would navigate to the home page. Scroll explicitly and keep the real href for
        // the status bar and "open in new tab".
        event.preventDefault();
        if (entry.details) {
          // Opening the <details> before scrolling makes the target measurable. Click its summary
          // so the lazy API part renders its table body too.
          if (!entry.element.open) {
            entry.element.querySelector("summary")?.click();
          }
        }
        entry.element.scrollIntoView({ behavior: "smooth", block: "start" });
        history.replaceState(null, "", `#${entry.id}`);
      });
      item.append(link);
      list.append(item);
    }

    observe(entries);
  }

  function observe(entries) {
    observer?.disconnect();
    const links = new Map(
      [...document.querySelectorAll(`#${railId} a`)].map((link) => [link.dataset.target, link]),
    );
    if (entries.length === 0 || links.size === 0) {
      return;
    }

    const visible = new Set();
    observer = new IntersectionObserver(
      (records) => {
        for (const record of records) {
          if (record.isIntersecting) {
            visible.add(record.target.id);
          } else {
            visible.delete(record.target.id);
          }
        }

        // The first heading in view wins; between headings the last one above the viewport does,
        // which is what ui.shadcn.com's scrollspy does.
        const active = entries.find((entry) => visible.has(entry.id)) ?? lastPassed(entries);
        for (const link of links.values()) {
          link.classList.toggle("is-active", link.dataset.target === active?.id);
        }
      },
      { rootMargin: "-70px 0px -70% 0px", threshold: 0 },
    );

    for (const entry of entries) {
      observer.observe(entry.element);
    }
  }

  function lastPassed(entries) {
    let active = null;
    for (const entry of entries) {
      if (entry.element.getBoundingClientRect().top <= 96) {
        active = entry;
      }
    }
    return active ?? entries[0];
  }

  function schedule() {
    cancelAnimationFrame(frame);
    frame = requestAnimationFrame(build);
  }

  new MutationObserver(schedule).observe(document.body, { childList: true, subtree: true });
  window.addEventListener("hashchange", schedule);
  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", schedule, { once: true });
  } else {
    schedule();
  }
})();
