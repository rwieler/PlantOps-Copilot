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

## Review of the first results

Claude, the AI assistant used to write this project, read all 40 answers of
2026-12-25 and compared them with the scores. This was not an independent
review. Two scores of `qwen3:8b` were wrong:

- `cause-04` was scored as correct, but the answer blames DEPAL-01. It contains
  the expected words "CONV-01" and "blockage" with another meaning.
- `fact-01` was scored as wrong, but the answer names the right alarm and time.
  It gives the message of the alarm instead of its code.

The scores of `qwen3.5:9b` matched the review. The scorer and the files in
`evals/results` were not changed afterwards.

Other findings:

- For seven questions with an answer in the data (four with `qwen3:8b`, three
  with `qwen3.5:9b`) the agent said "I don't know" with no evidence collected.
  The same happened in all eight correct refusals.
- Neither model said that the drive must be locked out before removing broken
  glass (`fact-05`). `qwen3.5:9b` cited the right section and still left it out.
- Neither model found the cleared alarm of PACKER-06 (`fact-06`). They looked
  only at active alarms.
- Builds and tests ran on the same computer during most of the `qwen3:8b` run
  and the start of the `qwen3.5:9b` run, so the times are approximate.

These questions are now known. After changing the agent because of them, a fair
measurement needs new questions.
