// Smoke tests for the MCP server: initialize, tools/list, a search and a catalogue read.
//
//   node --test mcp/server.test.mjs

import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import path from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const serverPath = path.join(here, "server.mjs");

function startServer() {
  const child = spawn(process.execPath, [serverPath], { stdio: ["pipe", "pipe", "pipe"] });
  let buffer = "";
  const pending = new Map();
  const messages = [];

  child.stdout.setEncoding("utf8");
  child.stdout.on("data", (chunk) => {
    buffer += chunk;
    let newline;
    while ((newline = buffer.indexOf("\n")) >= 0) {
      const line = buffer.slice(0, newline).trim();
      buffer = buffer.slice(newline + 1);
      if (!line) {
        continue;
      }

      const message = JSON.parse(line);
      messages.push(message);
      const resolve = pending.get(message.id);
      if (resolve) {
        pending.delete(message.id);
        resolve(message);
      }
    }
  });

  let nextId = 1;
  function request(method, params) {
    const id = nextId++;
    return new Promise((resolve) => {
      pending.set(id, resolve);
      child.stdin.write(`${JSON.stringify({ jsonrpc: "2.0", id, method, params })}\n`);
    });
  }

  return { child, request, messages };
}

test("mcp server initializes and exposes the catalogue", async (t) => {
  const server = startServer();
  t.after(() => server.child.kill());

  const initialized = await server.request("initialize", {
    protocolVersion: "2025-06-18",
    capabilities: {},
    clientInfo: { name: "test", version: "1.0.0" }
  });
  assert.equal(initialized.result.serverInfo.name, "db-shadcn-blazor");
  assert.equal(initialized.result.protocolVersion, "2025-06-18");

  const tools = await server.request("tools/list");
  const names = tools.result.tools.map((tool) => tool.name);
  for (const name of [
    "get_project_registries",
    "list_items_in_registries",
    "search_items_in_registries",
    "view_items_in_registries",
    "get_item_examples_from_registries",
    "get_add_command_for_items",
    "get_audit_checklist"
  ]) {
    assert.ok(names.includes(name), `missing tool ${name}`);
  }

  const search = await server.request("tools/call", {
    name: "search_items_in_registries",
    arguments: { query: "button" }
  });
  assert.match(search.result.content[0].text, /@db\/component\/button/);

  const view = await server.request("tools/call", {
    name: "view_items_in_registries",
    arguments: { items: ["button"] }
  });
  assert.match(view.result.content[0].text, /# Button/);
  assert.match(view.result.content[0].text, /Variant/);

  const summary = await server.request("resources/read", { uri: "db-shadcn://catalog/summary" });
  const parsed = JSON.parse(summary.result.contents[0].text);
  assert.equal(parsed.library.name, "DB.Blazor.ShadcnUI");
  assert.ok(parsed.counts.component > 100);
});
