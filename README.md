# PlantOps Copilot

[![CI](https://github.com/rwieler/PlantOps-Copilot/actions/workflows/ci.yml/badge.svg)](https://github.com/rwieler/PlantOps-Copilot/actions/workflows/ci.yml)

An AI assistant that helps operators investigate equipment alarms on a
fictional bottling line.

Ask *"Why did FILLER-03 stop?"* and the agent checks equipment status, alarms
and event history, searches the manuals, and suggests a diagnosis with its
sources.

> 🚧 **Work in progress.** Unchecked features below are planned.

## Roadmap

- [x] Deterministic plant simulator with known failure scenarios
- [x] MCP server exposing plant data as tools
- [x] RAG over equipment manuals, with cited sources
- [x] LLM agent with human approval for every proposed action
- [x] Evaluation suite, including questions it should refuse to answer
- [x] Local web interface
- [ ] OPC UA adapter

## Architecture

```mermaid
flowchart LR
    person([Person])

    subgraph cli["plantops (command line process)"]
        ask["ask"]
        investigator["Investigator agent<br/>calls tools"]
        reporter["Reporter agent<br/>no tools"]
        check["Citation check<br/>plain code"]
        proposals["proposals<br/>approve or reject"]
    end

    web["PlantOps.Web<br/>local page"]

    subgraph server["PlantOps.McpServer (child process)"]
        audit["Audit filter"]
        tools["5 plant tools"]
        search["Manual search"]
    end

    source{{"IEquipmentDataSource"}}
    simulator["Simulator"]
    opcua["OPC UA adapter<br/>(planned)"]
    manuals[/"Markdown manuals"/]
    db[("SQLite")]
    chat["Chat model<br/>Ollama or Azure OpenAI"]
    embeddings["Embedding model<br/>Ollama"]

    person --> ask --> investigator --> reporter --> check --> person
    person --> proposals --> db
    person --> web --> investigator
    web -->|"approve or reject"| db
    investigator <-->|"MCP over stdio"| audit --> tools
    audit --> db
    tools --> search --> manuals
    tools -->|"pending proposals"| db
    tools --> source
    simulator -.->|implements| source
    opcua -.->|will implement| source
    investigator --> chat
    reporter --> chat
    search --> embeddings
```

| Project | Responsibility |
|---|---|
| `PlantOps.Domain` | Types and interfaces, without dependencies |
| `PlantOps.Simulator` | Bottling line with five failure scenarios |
| `PlantOps.Storage` | SQLite: proposals, decisions, audit and vectors |
| `PlantOps.Rag` | Splits manuals and searches them by meaning |
| `PlantOps.McpServer` | Exposes the plant as MCP tools |
| `PlantOps.Agent` | Command line, investigation and human approval |
| `PlantOps.Web` | Local Blazor page over the same agent |
| `PlantOps.Evals` | Scores a real model on 20 questions |

## Build and test

Requires the .NET 10 SDK.

```shell
dotnet build
dotnet test
```

The tests need no model: chat and embeddings are faked. GitHub Actions runs them
on Linux and Windows.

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

## Web interface

The same agent in a browser, with the line, the steps while the model works, links
from each source to the manual section, and the proposals:

```shell
dotnet run --no-build --project src/PlantOps.Web
```

Then open <http://localhost:5210>. Options such as `--model`, `--ollama`,
`--database` and `--port` go after `--`.

There is no login. The page accepts connections only from the same computer and
refuses requests that come from other websites. Do not publish it on a network
or behind a proxy. To approve or reject, a person types the action and the
proposal number, so a single click is never enough. As with the command line, a
program that controls the browser could type it too.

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

## Evaluation results

Measured on 2026-12-25 with local models on an Intel Core Ultra 7 155H, using
its integrated GPU, on commit `3083982`. Each of the 20 questions was asked once.

| Metric | `qwen3:8b` | `qwen3.5:9b` |
|---|---|---|
| Correct cause | 7 of 10 (6 after review) | 7 of 10 |
| Correct fact | 1 of 6 (2 after review) | 4 of 6 |
| Correct source | 8 of 14 | 11 of 14 |
| Correct refusal | 4 of 4 | 4 of 4 |
| Said "I don't know" although the data has the answer | 4 of 16 | 3 of 16 |
| Median time per question | 93 s | 120 s |

Known problem: the agent sometimes gives up without collecting any evidence.
This explains every wrong "I don't know", and it means that the correct
refusals may also come from giving up. See
[how it is measured](docs/evaluation.md) and the
[full answers](evals/results).

## Technical decisions

| Decision | Reason | Cost |
|---|---|---|
| The model never approves anything. A person approves on the command line or the web page, and approval is not an MCP tool | A tool that exists can be called by mistake or through prompt injection | The person has to leave the conversation to decide |
| Two agents: one collects evidence, the other writes the report without tools | The report cannot trigger actions, and its JSON format is not mixed with tool calls | One more model request |
| Code checks every citation against the recorded tool results | A model can invent a source. Code cannot be persuaded | It proves that the source exists, not that it supports the claim |
| Tools run in a separate MCP server | Any MCP client can use the plant, and the agent has no private shortcut | A second process and serialization |
| Every tool call is written to the audit log before it runs | A call that crashes still leaves a trace | One database write per call |
| Vectors in SQLite, compared in memory behind an interface | Eight short manuals do not need a vector database | It would have to change for a large collection |
| The web page uses Blazor Server | It comes with .NET, runs the agent in the same process and needs no separate API or JavaScript build | It only works while connected, and suits one local user |
| Local models by default | No account, key or cost, and no data leaves the computer | Slower and weaker than large hosted models |
| The simulator is deterministic, with a fixed clock | Tests and evaluations have one known right answer | Real plants are messier |

More detail: [retrieval](docs/retrieval.md), [evaluation](docs/evaluation.md)
and the [data source contract](docs/equipment-data-source-contract.md).

## Limitations

- Everything is simulated. There is no connection to real equipment yet, and
  each run shows one scenario with one cause.
- The confidence level is the model's own opinion. In the runs so far it said
  "High" too easily, so read the evidence instead.
- An answer takes one to a few minutes on a laptop.
- Manual text is marked as data and the tools cannot execute anything, which
  limits prompt injection but does not make it impossible to mislead a model.
- The audit log and the approvals are ordinary SQLite rows. Someone with access
  to the file can change them.
- Questions and manuals are in English only.
- Azure OpenAI is supported in code but has not been tested against a real
  resource.

## Tech stack

.NET 10 · C# · Model Context Protocol · Microsoft Agent Framework · Ollama ·
SQLite · Blazor · OpenTelemetry · xUnit

## Disclaimer

Personal, non-commercial project. All equipment, data and manuals are
fictional. Not affiliated with any company and not intended for use with real
industrial equipment.