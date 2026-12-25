# Manual retrieval

## How it works

1. Each manual in [`manuals/`](../manuals) is split into one chunk per `##` section. HTML comments
   and invisible characters are removed first, because a person reviewing the manual would not see them.
2. `nomic-embed-text` turns each chunk into a vector. Vectors are stored in SQLite and computed
   again only when the manuals or the model name change.
3. A search compares the query with every chunk by cosine similarity and drops results below the
   threshold. Each result keeps its document and section, so that it can be cited.

## Threshold

Measured on 2026-12-25 with `nomic-embed-text` (Ollama id `0a109f422b47`), using the 28 questions in
[`RetrievalCalibrationTests`](../tests/PlantOps.IntegrationTests/RetrievalCalibrationTests.cs):

| Group | Questions | Score of the best result |
|---|---|---|
| Covered by the manuals | 14 | 0.660 to 0.825 |
| Unrelated to the plant | 8 | 0.480 to 0.629 |
| About the plant but not covered | 6 | 0.590 to 0.702 |

The expected manual was the best result for 14 of the 14 covered questions. The threshold is 0.64,
between the first two groups.

## Limitations

- The threshold was chosen with these same questions, so they do not prove how it performs on others.
  The gap between the groups is only 0.031.
- The threshold cannot detect a question about the plant that the manuals do not answer, such as the
  price of a part: 5 of those 6 questions scored above it. Refusing them is the job of the agent.
- Updating the model in Ollama under the same name does not rebuild the stored vectors. Delete the
  database to force it.

## Repeating the measurement

It needs Ollama running with `nomic-embed-text` and is skipped by default. In PowerShell:

```powershell
$env:PLANTOPS_OLLAMA_TESTS = "1"
dotnet test --project tests/PlantOps.IntegrationTests
```
