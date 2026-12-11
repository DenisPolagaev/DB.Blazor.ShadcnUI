# DB.Blazor.ShadcnUI website

**Live: https://denispolagaev.github.io/DB.Blazor.ShadcnUI/**

A standalone Blazor WebAssembly host for the documentation site. The demo under
`samples/DB.Blazor.ShadcnUI.Demo` is a Blazor Web App (a server host plus a WebAssembly client);
this project compiles the same documentation pages into a single static WebAssembly app, so it can
be published to GitHub Pages.

The pages, layouts and examples live in `samples/DB.Blazor.ShadcnUI.Demo.Client`; this project links
those sources (see the project file) instead of copying them, so the server demo and the website can
never drift.

## Run locally

```bash
npm run build          # library stylesheet
npm run build:demo     # docs stylesheet
npm run build:highlight
dotnet run --project website/DB.Blazor.ShadcnUI.Website
```

Open the URL printed by `dotnet run` (the standalone WebAssembly host picks a port and prints it).

Alternatively, publish and serve the static output:

```bash
npm run build:website
npm run serve:website
# http://127.0.0.1:5199/
```

## Deploy to GitHub Pages

`.github/workflows/website.yml` builds the site on every push to `main` and deploys it with
`actions/deploy-pages`.

One-time repository setup: **Settings → Pages → Build and deployment → Source: GitHub Actions**.

The site is published at `https://<owner>.github.io/DB.Blazor.ShadcnUI/`. A project site lives under
a sub-path, so the workflow rewrites `<base href>` before uploading. Set the repository variable
`WEBSITE_BASE_HREF` (for example `/` for a custom domain) to override the computed path.

## How the pieces fit

| Piece | Source |
| --- | --- |
| Pages, layouts, examples | `samples/DB.Blazor.ShadcnUI.Demo.Client` (linked) |
| Stylesheet, browser modules | `samples/DB.Blazor.ShadcnUI.Demo/wwwroot` and `styles/typeset.css` (copied at build) |
| Host (`index.html`, route shells, 404 fallback) | this project |
| Components, blocks, builder, icons | `src/*` project references |

## URLs on a sub-path

The internal links are **base-relative** (`docs/components/button`, not
`/docs/components/button`). The host page sets `<base href="/DB.Blazor.ShadcnUI/">`, so the same
markup resolves correctly on the project site and at `/` in the server demo. No JavaScript
rewrites links and no C# route code depends on a fixed leading slash.

GitHub Pages has no rewrite for deep links. The deployment writes `404.html` as a copy of the app
shell, so even an unknown route boots the app at the requested URL. It also writes an `index.html`
shell at every catalogued route (`scripts/build-route-stubs.mjs`): a request for
`/docs/components/button/` is a normal 200 response, while query-string preview variants use the
404 shell. There is no redirect and no `sessionStorage` state.

The host also disables Blazor's auto-start and starts it with a custom `loadBootResource` that adds
the deployment SHA to every framework URL. GitHub Pages caches `_framework` files for ten minutes,
and without the suffix a browser can keep an old assembly after a deploy; with it, a normal reload
picks up the new build. The `index.html` placeholder `__BUILD__` is replaced by the deploy workflow.
