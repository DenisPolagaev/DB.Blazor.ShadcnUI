// Minimal static file server for the published Blazor WebAssembly site.
//
//   npm run build:website
//   node scripts/serve-website.mjs artifacts/website/wwwroot 5199
//
// It falls back to index.html for extensionless paths, mirroring the 404 shim used on GitHub Pages
// for local deep-link checks.

import http from "node:http";
import fs from "node:fs";
import path from "node:path";

const root = path.resolve(process.argv[2] ?? "artifacts/website/wwwroot");
const port = Number(process.argv[3] ?? 5199);

const contentTypes = new Map([
  [".html", "text/html; charset=utf-8"],
  [".css", "text/css; charset=utf-8"],
  [".js", "text/javascript; charset=utf-8"],
  [".mjs", "text/javascript; charset=utf-8"],
  [".json", "application/json; charset=utf-8"],
  [".wasm", "application/wasm"],
  [".dll", "application/octet-stream"],
  [".dat", "application/octet-stream"],
  [".png", "image/png"],
  [".jpg", "image/jpeg"],
  [".svg", "image/svg+xml"],
  [".woff2", "font/woff2"],
  [".ico", "image/x-icon"],
  [".txt", "text/plain; charset=utf-8"]
]);

http.createServer((request, response) => {
  const url = new URL(request.url ?? "/", "http://localhost");
  const decoded = decodeURIComponent(url.pathname);
  let file = path.join(root, decoded);

  if (!file.startsWith(root)) {
    response.writeHead(403).end("forbidden");
    return;
  }

  if (url.pathname.endsWith("/")) {
    file = path.join(file, "index.html");
  }

  if (!fs.existsSync(file) || fs.statSync(file).isDirectory()) {
    const index = path.join(root, "index.html");
    if (!path.extname(url.pathname) && fs.existsSync(index)) {
      response.writeHead(200, { "content-type": contentTypes.get(".html") });
      fs.createReadStream(index).pipe(response);
      return;
    }

    response.writeHead(404, { "content-type": "text/plain; charset=utf-8" }).end("not found");
    return;
  }

  response.writeHead(200, {
    "content-type": contentTypes.get(path.extname(file).toLowerCase()) ?? "application/octet-stream",
    "cache-control": "no-store"
  });
  fs.createReadStream(file).pipe(response);
}).listen(port, "127.0.0.1", () => {
  console.log(`Serving ${root} at http://127.0.0.1:${port}/`);
});
