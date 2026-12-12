# AI usage

## Tools and what they were used for

- **Claude Code (Claude Opus 5.5)**, in the terminal, for most of the work: reading the Bangla brief and
  turning it into a requirements checklist, the API contract, the backend, the tests, Docker and deploy
  files, and these documents. It worked test-first: failing tests were committed before the code that
  made them pass (see the `test:` and `feat:`/`fix:` commit pairs).
- **Claude Code sub-agents** for separate pieces of work:
  - A TDD agent built the React frontend in its own git worktree, which I then merged.
  - Review agents (C#, database and security reviewers) read the finished backend and reported findings,
    which were then turned into failing tests and fixed.
- **Context7** (library documentation lookup) to check current APIs for .NET 10, EF Core, Npgsql,
  StackExchange.Redis and Scalar, instead of relying on the model's memory.

The design choices (gapless counter row, row locks, idempotency in PostgreSQL, Redis only for the catalog)
and their reasons are in [DECISIONS.md](DECISIONS.md). No AI output was committed on its word alone: each
change was checked against a real build, test run, log or the brief itself.

## Where the AI was wrong, and how it was caught

| Mistake | How it was caught |
| --- | --- |
| `dotnet add package` pulled the newest versions (11.x), which target .NET 11, into a .NET 10 project. | The build failed. Found the 10.x versions with `dotnet package search` and pinned them. |
| `dotnet sln add` left the solution file empty, and the AI carried on as if it had worked. | `dotnet test` found no tests. The `.slnx` file was written by hand. |
| The test project used the old VSTest runner, which the .NET 10 SDK no longer supports. | `dotnet test` refused to run. Switched to Microsoft.Testing.Platform (`global.json`). |
| `dotnet ef migrations add --namespace …` wrote the model snapshot into a stray `Ledger/Api/…` folder. | Seen in the file tree after the command. The snapshot was moved and the folder deleted. |
| A review agent reported that CORS headers are lost on error responses, so the UI could not read `400` errors. | A test for it passed before any fix: ASP.NET Core's CORS middleware adds its headers when the response starts. The finding was wrong; the test stays as a guard. |
| Its other findings were real: a report for `9999-12-31` gave a `500`, idempotency records were never deleted, the student list had no limit. | Each was written as a failing test first, then fixed. |
| The AI's first UI code left the form fields editable while a payment, reversal or admission was being saved. An edit in that moment swapped the Idempotency-Key, so a retry after a lost response could save the payment twice. A reversal retried after a branch change also reused its key. | A second review agent, focused on the React code, found them. Each became a failing test (9 in all), then was fixed. |
| That review agent suggested a 30-second request time limit. On Render's free plan the API sleeps when idle and takes about a minute to wake, so every first request after a quiet spell would have failed. | Checked against the free-plan limits before applying it; the limit is 90 seconds. |
| The first tests for the Swagger documentation used assertions like `x?.GetValue<string>().Should()…`. When a description was missing, `?.` skipped the whole assertion, so two tests passed against an API that had no descriptions. | Checked that every new test failed before the fix: two passed, which gave it away. The values are now wrapped in parentheses so the assertion always runs. |
| The first load test filled every student's due within seconds, so most requests were `422` and the throughput figure was meaningless. | Read the status-code breakdown. The fees and student count were raised before the results went into the README. |
| A draft README said the admission screen shows the discount before saving; it shows the server's figures after saving. A draft of DECISIONS.md said the backend tests take about a minute; they take about 7 seconds. | Checked each claim against the code and the test output before committing. |
| The first English version of the brief translated "টাকা সরানো" too loosely. | Re-read against the Bangla PDF and corrected: it means money being siphoned off, that is, stolen. |

The general lesson: anything the AI says it ran or found gets checked against real output (a build, a test
run, a log, the actual file) before it is trusted.
