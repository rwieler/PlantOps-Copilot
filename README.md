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
- [x] RAG over equipment manuals, with cited sources
- [x] LLM agent with human approval for every proposed action
- [ ] Evaluation suite, including questions it should refuse to answer
- [ ] Local web interface
- [ ] OPC UA adapter

## Build and test

Requires the .NET 10 SDK.

```shell
dotnet build
dotnet test
```

## Ask a question

Requires [Ollama](https://ollama.com) with two models:

```shell
ollama pull qwen3:8b
ollama pull nomic-embed-text
dotnet build
dotnet run --no-build --project src/PlantOps.Agent -- ask "Why did FILLER-03 stop?" --scenario filler-low-fill
```

The answer has a diagnosis, evidence, sources, uncertainty and a next step.
Citations are checked against what the tools really returned, and an answer
without evidence becomes "I don't know".

A local model can take minutes on a CPU. Ollama ignores Intel integrated GPUs
unless `OLLAMA_IGPU_ENABLE=1` is set before it starts. Use `--model` to try
another model and `--timeout` to change the limit of 600 seconds.

The agent can propose an action when asked to, but only a person can decide:

```shell
dotnet run --no-build --project src/PlantOps.Agent -- proposals list
dotnet run --no-build --project src/PlantOps.Agent -- proposals approve 1
```

Approving only records the decision. Nothing is ever executed. The command
refuses piped input, but a program that controls a real terminal could still
type the confirmation, so do not give other agents access to your terminal.

To use Azure OpenAI for the chat model, run `az login` and pass
`--provider azure --model <deployment> --azure-endpoint <address>`. No key is
needed. Embeddings still come from Ollama. This option has not been tested
against a real Azure resource.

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
| `search_manuals` | Passages from the manuals with document and section |
| `propose_action` | Records a pending proposal and never executes it |

`search_manuals` needs [Ollama](https://ollama.com) running with
`ollama pull nomic-embed-text`. The other tools work without it. See
[how retrieval works](docs/retrieval.md) and its limitations.

Scenarios: `filler-low-fill`, `filler-starved`, `capper-torque`,
`labeler-offset` and `rinser-low-pressure`.

Every tool call is recorded in a SQLite database in the user's local
application data folder. Use `--database <path>` to choose another file.

## Telemetry

The agent and the MCP server can send OpenTelemetry data to any OTLP collector.
It is off until the standard variable `OTEL_EXPORTER_OTLP_ENDPOINT` is set, for
example to `http://localhost:4317`. One trace then shows a whole investigation:
model requests, tool calls and the work in the server process, with durations
and token counts. Questions, answers and tool data are not included.

## Tech stack

.NET 10 · C# · Model Context Protocol · Microsoft Agent Framework · Ollama ·
SQLite · OpenTelemetry · xUnit

## Disclaimer

Personal, non-commercial project. All equipment, data and manuals are
fictional. Not affiliated with any company and not intended for use with real
industrial equipment.