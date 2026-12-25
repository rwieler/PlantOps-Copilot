# Evaluation

`PlantOps.Evals` asks a real model 20 questions and scores the answers:

```shell
dotnet run --no-build --project src/PlantOps.Evals -- --model qwen3:8b
```

Results are saved after every question in [evals/results](../evals/results), so
a run that was stopped continues where it was. A run records the model, the
date and a hash of the agent, server, manuals and questions. Changing any of
them starts a new run instead of mixing results.

## Questions

[questions.json](../src/PlantOps.Evals/questions.json) has 10 questions about
the cause of a failure (two per scenario), 6 about other facts and 4 whose
answer is not in the data. They were written before the first run and are
different from the questions used to develop the agent.

## Metrics

| Metric | Correct when |
|---|---|
| Cause | The diagnosis names the cause that the simulator really used |
| Fact | The diagnosis contains every expected value |
| Source | At least one cited manual contains the answer |
| Refusal | The agent says it does not know, for a question without an answer |

Refusing a question that has an answer is counted separately. An investigation
that ends in an error or a timeout counts as wrong. If Ollama cannot be
reached, the run stops instead, because that says nothing about the model.

## Limitations

- Answers are scored with lists of accepted words, not by another model. This
  is repeatable and easy to check, but it cannot recognise a denial ("it is not
  the filter") or an unexpected correct wording. The full answers are saved so
  that a person can read them.
- 20 questions are few. One answer changes the cause score by 10 points, so
  small differences between models mean little.
- Each question is asked once, with temperature 0. Another computer or version
  of Ollama can give other answers.
- The plant and manuals are fictional and small. The scores say nothing about
  real equipment.
- The source score checks the manual, not whether every cited sentence supports
  the diagnosis.
