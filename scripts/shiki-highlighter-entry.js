// Demo entry for the optional shiki bridge: bundles `dp-shiki-highlighter.js` (which imports the
// same shiki the React docs use) into one self-contained ES module and registers it on `window`.
//
// Built by `npm run build:highlight` into
// `samples/DB.Blazor.ShadcnUI.Demo/wwwroot/dp-shiki-highlighter.js`.
//
// A host that does not load the bundle, or a browser that fails to run it, keeps the plain text:
// `CodeBlockContent` never depends on the highlighter.

import { highlight } from "../src/DB.Blazor.ShadcnUI/wwwroot/dp-shiki-highlighter.js";

if (typeof window !== "undefined") {
  window.DPShadcnCodeBlockHighlighter = highlight;
  window.dispatchEvent(new Event("dp-shadcn-highlighter-ready"));
}
