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
- [ ] MCP server exposing plant data as tools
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

## Tech stack

.NET 10 · C# · Model Context Protocol · Microsoft Agent Framework · Ollama ·
SQLite · OpenTelemetry · xUnit

## Disclaimer

Personal, non-commercial project. All equipment, data and manuals are
fictional. Not affiliated with any company and not intended for use with real
industrial equipment.