# Improvement Ideas

This document collects possible improvements for `crap4csharp`. The priorities are based on the current CLI implementation and the comparison with interactive C# CRAP analyzers such as the VS Code CodeLens project.

The project should remain a standalone `.NET` command-line tool and should not become dependent on VS Code, Node.js, or an LSP server.

## Implemented Foundations

### Complexity contract

`crap4csharp` uses a syntax-based cyclomatic-complexity count; it does not build
a semantic model or control-flow graph. The counted constructs and their
policies are documented in `docs/complexity.md` and covered by
`crap4csharp.tests/ComplexityWalkerTests.cs`. For example,
`a && b ? 1 : 0` has complexity `3` (base `1`, `&&` adds `1`, and `?:` adds
`1`).

`??`, `??=`, pattern `and`/`or`, switch arms and guards, and exception filters
have explicit counting rules. Local functions, lambdas, and anonymous methods
are separate executable units; their decisions do not inflate the enclosing
unit. Async and iterator syntax add no points by themselves.

### Coverage handling

Reports distinguish measured coverage, measured zero coverage, and unknown
coverage. Unknown values render as `N/A` in the table and `null` in JSON, and
do not produce a CRAP score. Cobertura mapping already normalizes path
separators, resolves report- and project-root-relative paths, handles XML
namespaces, avoids ambiguous basename matches, and merges duplicate lines and
multiple reports. These behaviors have focused tests.

### CLI workflow

The CLI already supports `.crap4csharp.json` include/exclude configuration,
table and JSON output, baseline save/compare, whole-file `--changed`
selection, and `--plan`. Test-project selection controls which tests run, not
which solution sources are analyzed. Changed-file runs can infer related test
projects from evaluated MSBuild references and `IsTestProject` values;
`--plan` previews source and test selection without running tests.

## Remaining Design Areas

The sections below describe possible extensions to the implemented baseline.
The **Suggested Roadmap** at the end marks which items are verified complete
and which remain future work.

### 8. Improve test-command execution

The default test command is convenient, but shell execution has platform and quoting risks. Improvements could include:

- Using structured process arguments for the default/custom root-level command;
  explicit `--test-project` runs already use `ProcessStartInfo.ArgumentList`.
- Supporting `--test-filter` directly so coverage can be collected from a selected subset of tests within each test project.
- Passing `--results-directory` safely.
- Supporting `--no-build` and `--no-restore`.
- Capturing test output in a log file.
- Preserving the test process exit code and error details.
- Avoiding shell-specific quoting where possible.
- Supporting a configurable test timeout and reliable cancellation of the
  `dotnet test` process tree.

Implemented for `--changed` runs without an explicit test project: the tool
maps selected source files to owning projects, then uses evaluated MSBuild
project references—including transitive references—to select solution projects
marked `IsTestProject`. An explicit `--test-project` remains an override. If
inference finds no unambiguous solution or safe match, it stops rather than
falling back to testing the entire solution. The `--plan` preview shows each
inferred project and its matching source-project reference. See the README and
usage guide for behavior and limitations.

Test filtering should be configurable because frameworks and repository tag
conventions differ. A policy may exclude known slow or integration-test
categories, but the preview must show the exact filter and selected project(s).

Example future usage:

```bash
crap4csharp \
  --test-project tests/Orders.Tests/Orders.Tests.csproj \
  --test-filter FullyQualifiedName~Orders
```

Keep `--test-command` as an escape hatch for unusual projects.

### 10. Add useful report formats

The current table and JSON reports are a good foundation. Consider adding:

- CSV for spreadsheets.
- SARIF for code-scanning systems.
- JUnit-style quality reports.
- Markdown summaries for pull requests.

A SARIF result could identify the method location and include:

- CRAP score.
- Cyclomatic complexity.
- Coverage percentage.
- Risk classification.
- Suggested action.

### 11. Baseline and changed-code analysis

A project may contain existing high scores that cannot be fixed immediately. The CLI now supports versioned JSON snapshots and comparison runs, allowing teams to prevent new risk without requiring an immediate cleanup of the whole repository.

Save the current analysis with `--update-baseline` (default file: `.crap4csharp-baseline.json`) and compare a later run with `--baseline <file>`. Changed-file selection through `--changed` can be combined with a saved baseline to focus the comparison on edited files.

Future changed-code selection could use Git diff hunks to select executable
units whose source spans intersect edited lines. This would complement the
current whole-file `--changed` behavior. Define how nested functions and
lambdas are selected when an edited line belongs to an enclosing or nested
unit, and keep file-level selection available for callers who want it.

The current regression policy is:

- A new executable unit is a regression when its score exceeds `--threshold`.
- A matched executable unit is a regression when its CRAP score increases.
- Existing high scores that do not increase are allowed in baseline mode.
- Saving a baseline records existing results without applying the threshold gate.
- Missing coverage remains unknown and is not compared as zero.
- Baselines use repository-relative source paths in Git worktrees (analysis-root-relative otherwise) and executable names; duplicate names are paired by nearest line.
- `--update-baseline` cannot be combined with `--changed`, preventing a partial run from replacing a full snapshot.
- Removed units are not reported as regressions; comparison only evaluates units in the current analysis scope.

Future refinements could improve identity across method renames or major code movement and add structured baseline-diff output.

### 12. Make thresholds configurable by risk category

A single global threshold is useful, but teams may want different policies:

- Warning threshold.
- Error threshold.
- Maximum complexity threshold.
- Minimum coverage for high-complexity methods.
- Maximum number of new high-risk methods.

Example:

```json
{
  "thresholds": {
    "warning": 15,
    "error": 30,
    "maximumComplexity": 15,
    "minimumCoverageWhenComplexityAtLeast": {
      "complexity": 10,
      "coverage": 0.8
    }
  }
}
```

### 13. Improve report output

Implemented report controls include `--top`, `--min-score`, selectable sorting,
opt-in paths relative to the analysis root, and a displayed-versus-total count
in table output. These affect presentation only; threshold and baseline checks
still use the full analyzed metric set. See the README and bundled usage guide.

Potential follow-ups are stable risk labels, a summary of unknown coverage
mappings, and suggested actions for agreed risk bands. Preserve the current
JSON metric properties; version the schema if external consumers require an
explicit compatibility contract.

### 15. Add a library API

Keep the CLI thin and expose reusable components for future integrations:

```text
CrapCalculator
CSharpComplexityAnalyzer
CoverageData
ReportWriter
```

A separate library project would allow:

- Unit testing without invoking a process.
- Future MSBuild integration.
- A future editor integration without changing the CLI.
- Other tools to consume the analyzer without parsing console output.

This should be done without making the CLI dependent on an editor protocol.

### 16. Add optional MSBuild integration

A future MSBuild package could run the analyzer as part of a build, while keeping the standalone tool as the primary product.

Possible modes:

```bash
dotnet build /p:CrapAnalysis=true
```

This should remain optional. The core analyzer should not depend on MSBuild project evaluation when invoked directly.

### 17. Improve release and packaging workflow

Before publishing the tool:

- Add package metadata and repository links.
- Add a package icon if desired.
- Generate a changelog.
- Validate the package in a clean temporary tool path.
- Test global and local tool installation.
- Test Windows, Linux, and macOS paths.
- Decide whether the tool is framework-dependent or self-contained.
- Document supported .NET versions.

A GitHub Actions workflow should run build, tests, package validation, and a smoke-test installation.

### 18. Add observability and diagnostics

A verbose mode would make failures easier to diagnose:

```bash
crap4csharp --verbose
```

Useful diagnostics include:

- Test command and exit code after execution.
- Coverage report selected.
- Coverage files that were considered.
- Unmatched coverage paths.
- Methods that could not be parsed.
- Number of methods analyzed.
- Time spent in each phase.

The `--plan` preview now shows selected files and executable units, test scope,
the test command, and the results-directory cleanup before execution. It does
not provide runtime diagnostics such as the resulting exit code or coverage
mapping details.

Diagnostics should go to stderr so JSON stdout remains machine-readable.

## Suggested Roadmap

### Completed

- Syntax-based complexity contract, documented examples, decision-construct
  tests, and separate analysis of local functions, lambdas, and anonymous
  methods (`docs/complexity.md`, `crap4csharp.tests/ComplexityWalkerTests.cs`).
- Metric-calibration fixtures covering complexity, Cobertura coverage, CRAP
  scores, and unknown coverage (`crap4csharp.tests/Fixtures/MetricCalibration`).
- Unknown-coverage handling in table/JSON output; Cobertura namespace and path
  normalization, report/project-relative path resolution, ambiguous-file
  protection, duplicate-line handling, and multi-report merging.
- `.crap4csharp.json` include/exclude configuration and explicit `--config`.
- Versioned baseline save/compare and whole-file `--changed` selection.
- Explicit test-project selection; for changed-file runs, test-project
  inference from evaluated MSBuild references and `IsTestProject`, with a
  read-only `--plan` preview.
- Table and JSON report formats, plus `--help`, `--guide`, and `--examples`.
- Report-only `--top`, `--min-score`, `--sort score|complexity|coverage|location`,
  and opt-in analysis-root-relative paths. These options do not change threshold
  or baseline evaluation.

### Near term

- Add coverage diagnostics and freshness reporting, including the report path,
  timestamp, and method-to-file/line mapping; consider a configurable policy
  for missing coverage.
- Add changed-line or changed-method selection; `--changed` currently selects
  whole files.
- Add test-run controls such as `--test-filter`, argument-safe default command
  execution, `--no-build`, `--no-restore`, output logging, and a configurable
  timeout with process-tree cancellation.
- Add structured reports such as SARIF and Markdown (and consider CSV/JUnit).

### Medium term

- Add configurable risk-category thresholds and policies.
- Add stable risk labels to table/JSON output after agreeing on category bands.
- Add a summary of unknown coverage mappings to reports or verbose diagnostics.
- Add more coverage format adapters.
- Version the JSON report schema if external consumers depend on it.

### Long term

- Separate the analyzer into a reusable library project.
- Evaluate optional semantic/CFG complexity analysis against the existing
  syntax-based calibration fixtures before changing scores.
- Add parallel analysis and caching if measurements show analysis time warrants
  it.
- Add optional MSBuild integration.
- Consider editor integrations as separate clients of the library.

## Guiding Principle

Use the score to direct engineering attention, not to create a number-only quality contest.

A useful implementation should make it easy to answer:

1. Which method is risky?
2. Is the risk caused by complexity, missing coverage, or both?
3. What source line should be inspected?
4. Did the score improve after the change?
5. Did the change introduce a new high-risk method?

