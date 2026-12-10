# DB.Blazor.ShadcnUI MCP server

The same idea as `shadcn mcp`, for the Blazor port: an MCP server that lets an AI assistant browse,
search and read the component catalogue instead of guessing at the API.

It is dependency-free Node (18+), speaks MCP over stdio and reads `catalog.json` next to
`server.mjs`.

## Configure

Any MCP client that supports stdio works. Use the absolute path to `server.mjs` when the client
does not start from the repository root.

`.mcp.json` (Claude Code, Cursor, OpenCode):

```json
{
  "mcpServers": {
    "db-shadcn-blazor": {
      "command": "node",
      "args": ["mcp/server.mjs"]
    }
  }
}
```

`.vscode/mcp.json` (GitHub Copilot):

```json
{
  "servers": {
    "db-shadcn-blazor": {
      "command": "node",
      "args": ["mcp/server.mjs"]
    }
  }
}
```

Codex (`~/.codex/config.toml`):

```toml
[mcp_servers.db-shadcn-blazor]
command = "node"
args = ["mcp/server.mjs"]
```

Restart the client and ask:

- “Show me the components in the @db registry.”
- “Find a dialog component and show its parameters.”
- “Give me the Razor example for a Card with a form.”
- “What is the install snippet for the sidebar blocks?”
- “Audit this page against the DB.Blazor.ShadcnUI rules.”

## Tools

| Tool | Purpose |
| --- | --- |
| `get_project_registries` | The `@db` registry, item counts and the current project's Blazor/package context |
| `list_items_in_registries` | Paginated list by type (`component`, `ai-element`, `block`, `guide`, `chart`, `graph`) |
| `search_items_in_registries` | Fuzzy search over names, slugs, groups and descriptions |
| `view_items_in_registries` | Full API: types, parameters, defaults, events, XML summaries and examples |
| `get_item_examples_from_registries` | Complete Razor examples matching a title or component |
| `get_add_command_for_items` | Package, imports, stylesheet, root class and docs links |
| `get_audit_checklist` | Blazor-specific verification checklist |
| `list_presets` | The eight presets and their stylesheet paths |
| `get_installation` | Full installation guide |
| `get_skill` | The skill text (SKILL.md) |

The item naming mirrors the shadcn MCP: `@db/component/button`, `@db/block/sidebar-01`,
`@db/guide/installation`. Bare slugs (`button`) are accepted too.

It also exposes resources (`db-shadcn://catalog/summary`, `db-shadcn://installation`,
`db-shadcn://presets`, `db-shadcn://skill`, `db-shadcn://component/{slug}`) and prompts
(`add-component`, `compose-page`, `review-ui`).

## Catalogue

`catalog.json` is generated from the library and the docs:

```bash
npm run build:mcp-catalog
# or
dotnet run --project tools/DB.Blazor.ShadcnUI.Catalog -- mcp/catalog.json
```

The generator reads the docs catalogue (`DocCatalog`), the component family map
(`ComponentFamilies`) and the shipped assembly through `ComponentApi`, so the parameter tables come
from the same XML docs the website renders. Regenerate it after changing a component's parameters.

## Difference from `shadcn mcp`

shadcn's MCP installs source files from registries into the project. This library is installed as
NuGet packages and the components are compiled, so the server is read-only: it returns the exact
API and examples, and `get_add_command_for_items` returns the `dotnet add package` and host setup
instead of an `add` command.
