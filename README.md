# PlantOps Copilot

An AI assistant that helps operators investigate equipment alarms on a
fictional bottling line.

Ask *"Why did FILLER-03 stop?"* and the agent checks equipment status, alarms
and event history, searches the manuals, and suggests a diagnosis with its
sources.

> 🚧 **Work in progress.** The features below are planned and will be checked
> off as they are completed.

## Roadmap

- [x] Deterministic plant simulator with known failure scenarios
- [x] MCP server exposing plant data as tools
- [ ] RAG over equipment manuals, with cited sources
- [ ] LLM agent with human approval for every proposed action
- [ ] Evaluation suite, including questions it should refuse to answer
- [ ] OPC UA adapter

## Build and test

Requires the .NET 10 SDK.

```shell
dotnet build
dotnet test
```

## MCP server

After `dotnet build`, VS Code can start the server from
[.vscode/mcp.json](.vscode/mcp.json). Clients that read a workspace-root
[.mcp.json](.mcp.json) can use that file instead. To start it by hand, run:

```shell
dotnet src/PlantOps.McpServer/bin/Debug/net10.0/PlantOps.McpServer.dll --scenario filler-low-fill
```

| Tool | Purpose |
|---|---|
| `get_equipment_status` | Current state and latest readings of a machine |
| `list_active_alarms` | Active alarms, optionally by severity |
| `get_event_history` | Up to 20 past events of a machine in an interval |
| `propose_action` | Records a pending proposal and never executes it |

Scenarios: `filler-low-fill`, `filler-starved`, `capper-torque`,
`labeler-offset` and `rinser-low-pressure`.

Every tool call is recorded in a SQLite database in the user's local
application data folder. Use `--database <path>` to choose another file.

## Tech stack

.NET 10 · C# · Model Context Protocol · Microsoft Agent Framework · Ollama ·
SQLite · OpenTelemetry · xUnit

## Disclaimer

Personal, non-commercial project. All equipment, data and manuals are
fictional. Not affiliated with any company and not intended for use with real
industrial equipment.