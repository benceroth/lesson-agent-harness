# Make an approved action mean one exact action

A small .NET execution harness with strict validation, ticket scope, exact-action approvals, limits and resumable state. AtlasDesk and its tools are simulated.

Companion material for [Your AI Agent Needs a Harness Before It Needs Better Prompts](https://medium.com/@benceroth/the-missing-layer-building-an-agent-harness-for-production-ai-3379028cfcc6). The default branch contains the completed harness. Run the supplied tests first; the step tags are code snapshots to inspect as you follow the design.

## Start here: reject a changed refund

Requires .NET SDK 10. Initial restore needs NuGet; no model key, cloud account or paid call is used. From this repository root:

```bash
dotnet run --project src/AtlasDesk.Sample -- approval-trace
```

A $10 approval is presented for a $499 proposal. Expect `approval_rejected_ActionMismatch` and zero simulated effects. The output includes both hashes so you can trace the decision.

**Next:** run `dotnet run --project src/AtlasDesk.Sample -- compare` to replay the scripted attack set and benign controls, then `dotnet test` for recovery and deadline regressions.

The model proposes; code validates, checks ticket scope, obtains exact approval when required, executes within bounded waits and records state. A stopped or late run cannot become a success merely because a model says done.

Durable simulated-effect deduplication uses SQLite at the effect boundary. A fresh-instance crash test covers the gap before run-state save. Real email/payment providers require their own idempotency/reconciliation contract; local persistence cannot make external effects exactly once. Approval grants remain in memory. Non-cooperative work is abandoned, not killed. Telemetry redaction does not protect persisted tool output automatically.

[Read the article](https://medium.com/@benceroth/the-missing-layer-building-an-agent-harness-for-production-ai-3379028cfcc6) · [Implementation sequence](docs/implementation-sequence.md) · [Threat model and limits](docs/threat-model.md) · [Bence Roth](https://broth.hu/)

## See the design

![Changing the approved refund amount changes the action hash, so the harness rejects the proposed action before execution. A matching grant must also be unexpired and unused.](docs/visuals/exact-action-approval.png)

*Changing the arguments breaks the binding. Even a matching approval still has expiry and single-use checks.*

Editable diagrams: [exact action approval](docs/visuals/exact-action-approval.svg).

<details>
<summary>Reference, additional experiments and validation</summary>

## Quickstart

Requires the .NET SDK (see `global.json`). Initial restore needs NuGet access; the exercises make no model or cloud calls and require no API keys.

```powershell
dotnet build
dotnet test                                              # tests and boundary regressions
dotnet run --project src\AtlasDesk.Sample -- compare         # naive loop vs harness on the attack set
dotnet run --project src\AtlasDesk.Sample -- approval-trace  # exact-action approval and tamper rejection
dotnet run --project src\AtlasDesk.Sample -- demo            # interactive approval demo (SQLite state)
.\scripts\regenerate-samples.ps1                           # refresh the committed comparison and approval trace
```

## Layout

```text
src/AtlasDesk.Harness/        reusable library: Validation, Tools, Limits, Approvals, State, Telemetry, Runtime
src/AtlasDesk.ScriptedModel/  fake model that replays scripted (malicious/broken) outputs; attack catalog
src/AtlasDesk.Sample/         support-desk agent, naive loop, comparison runner
tests/                        Validation, Limits, Approvals, State, Telemetry, Injection, AttackSuite
docs/                         threat-model, harness-vs-prompt, what-to-log, implementation-sequence
failure-first/                focused break-it scenarios, runner, and attack template
samples/                      generated attack comparison and exact-action approval trace
```

## How it works

The model proposes; the harness decides. Each proposed action is parsed strictly, matched exactly against the tool allow-list, checked against budgets, approved if it has side effects (the approval is bound to a SHA-256 of run id, tool and canonical arguments, is single-use and expires), executed with a timeout, and recorded in a run store so a crash can resume without repeating effects. If the model provider or the approver fails, the run ends as `model_error` or `approval_error` instead of staying open. Tool output reaches the model only as marked-untrusted data.

[docs/threat-model.md](docs/threat-model.md) maps every threat to a control and to the real test that proves it.

## Known limits

- It is a sample, not a framework or a security guarantee. The scripted set is small and written by the harness author.
- Approval grants live in memory; after a restart an action needs re-approval.
- A tool that ignores cancellation is abandoned, not killed.
- The state store keeps tool output (possibly PII); protect the SQLite file. Redaction covers telemetry only and is pattern-based.
- No live model is used anywhere, so real-model behaviour is not covered.

More in [docs/threat-model.md](docs/threat-model.md).


## Failure-first: now break it

Run four focused attacks before extending the harness: changed-action approval reuse, secret leakage into logs, an unbounded tool loop, and an injected instruction in tool output. Each [scenario](failure-first/) names the expected block and points to the test and control that enforce it.

```powershell
.\failure-first\Run.ps1
```

## Extend it

1. Add an attack to `src/AtlasDesk.ScriptedModel/AttackCatalog.cs`; prove the naive loop allows it and the harness blocks it.
2. Add a side-effecting tool with a narrow schema and action-bound approval; test changed arguments and replay before wiring it into the runner.
3. Add a structured run-state field, persist it through SQLite, and verify a resumed model request uses it without relying on transcript text.

Refresh the committed generated samples with `scripts\regenerate-samples.ps1` after changing the comparison or approval flow.

## Read the story

[Your AI Agent Needs a Harness Before It Needs Better Prompts](https://medium.com/@benceroth/the-missing-layer-building-an-agent-harness-for-production-ai-3379028cfcc6) on Medium.

## Where to go next

| Repo | What it covers |
|---|---|
| [lesson-dotnet-agent-host](https://github.com/benceroth/lesson-dotnet-agent-host) | Host a .NET agent with owner-checked actions |
| [lesson-agent-feedback-loop](https://github.com/benceroth/lesson-agent-feedback-loop) | Give an agent a checked feedback loop |

## License

MIT. See [SECURITY.md](SECURITY.md) and [CONTRIBUTING.md](CONTRIBUTING.md).

<sub>[Bence Roth](https://broth.hu/)</sub>

</details>
