# Improvement Ideas

This document collects possible improvements for `crap4csharp`. The priorities are based on the current CLI implementation and the comparison with interactive C# CRAP analyzers such as the VS Code CodeLens project.

The project should remain a standalone `.NET` command-line tool and should not become dependent on VS Code, Node.js, or an LSP server.

## Priorities

### 2. Define the complexity contract

Document exactly what contributes to cyclomatic complexity. The current implementation uses a syntax-based count, while some reference analyzers use Roslyn control-flow graphs.

The project should choose one of these approaches deliberately:

- **Syntax-based mode:** predictable, fast, and independent of semantic compilation.
- **CFG-based mode:** potentially more accurate, but requires semantic models and careful handling to avoid double-counting.
- **Hybrid mode:** use one authoritative algorithm and use syntax only for constructs the CFG does not represent.

Do not add CFG counting on top of syntax counting without calibration tests. An `if` or loop must not be counted twice.

A future `docs/complexity.md` should contain examples such as:

```csharp
int Plain() => 1;                         // CC = 1
int Branch(bool value) => value ? 1 : 0; // CC = 2
int Combined(bool a, bool b) => a && b ? 1 : 0; // CC = 4
```

The examples should be verified by automated tests.

### 3. Count more C# decision constructs

Review and test support for constructs that are currently missing or need an explicit policy:

- Null-coalescing: `??`.
- Null-coalescing assignment: `??=`.
- Pattern combinators: `and`, `or`, and `not`.
- Property and relational patterns.
- `switch` sections and guards.
- `when` filters in exception handlers.
- `yield` and iterator control flow.
- Async state-machine constructs.

The goal is not to count every syntax node. The goal is to count independent execution paths consistently and explainably.

Local functions, lambdas, and anonymous methods are analyzed as separate
executable units. Their decisions are excluded from containing-unit complexity,
and shared Cobertura lines belong to the innermost unit. Tests and the naming
and coverage-attribution policy are documented in `docs/complexity.md`.

### 5. Improve coverage semantics

The current analyzer accepts coverage as a fraction from `0.0` to `1.0`. Keep that internal contract, but distinguish these states in reports:

- `Measured`: a coverage report contained matching executable lines.
- `Uncovered`: matching lines were present, but none were hit.
- `Unknown`: no coverage report or no matching file/line data was available.

The analyzer now preserves missing or unmatched coverage as unknown. Reports use `N/A` and do not calculate a CRAP score for those methods. Measured `0%` coverage remains distinct from unknown coverage.

Consider adding a command-line policy:

```text
--missing-coverage fail
--missing-coverage zero
--missing-coverage skip
```

The default should be documented and consistent in table, JSON, and exit-code behavior.

### 6. Make coverage mapping more reliable

Cobertura reports can use different path formats. Improve mapping with these safeguards:

- Normalize `/` and `\\` consistently.
- Prefer exact absolute-path matches.
- Resolve paths relative to the coverage report directory and project root.
- Use source-root configuration when available.
- Avoid basename-only matching when two files share the same name.
- Report ambiguous matches instead of silently selecting one.
- Support Cobertura XML namespaces.
- Deduplicate line entries from multiple classes or partial reports.

A diagnostic mode would help:

```bash
crap4csharp --coverage coverage.cobertura.xml --explain-coverage
```

It could show which coverage file and line entries were used for each method.

### 8. Improve test-command execution

The default test command is convenient, but shell execution has platform and quoting risks. Improvements could include:

- Accepting repeated arguments instead of one shell command string.
- Supporting `--test-filter` directly so coverage can be collected from a selected subset of tests within each test project.
- Keeping source-analysis selection independent from test-runner selection; `--test-project` controls which tests run, not which solution source files are analyzed.
- Passing `--results-directory` safely.
- Supporting `--no-build` and `--no-restore`.
- Capturing test output in a log file.
- Preserving the test process exit code and error details.
- Avoiding shell-specific quoting where possible.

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
- Baseline comparison output.

A SARIF result could identify the method location and include:

- CRAP score.
- Cyclomatic complexity.
- Coverage percentage.
- Risk classification.
- Suggested action.

### 11. Baseline and changed-code analysis

A project may contain existing high scores that cannot be fixed immediately. The CLI now supports versioned JSON snapshots and comparison runs, allowing teams to prevent new risk without requiring an immediate cleanup of the whole repository.

Save the current analysis with `--update-baseline` (default file: `.crap4csharp-baseline.json`) and compare a later run with `--baseline <file>`. Changed-file selection through `--changed` can be combined with a saved baseline to focus the comparison on edited files.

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

### 13. Improve output for people

Borrow the useful visual language from editor integrations without adding an editor dependency.

Recommended table columns:

```text
Score  Risk  Coverage  CC  File:Line  Method
```

Useful additions:

- Stable risk labels.
- `--top <count>`.
- `--min-score <number>`.
- `--sort score|complexity|coverage|location`.
- Relative paths instead of absolute paths by default.
- A summary of unknown coverage mappings.
- A suggested next action for each risk band.

The JSON schema should remain stable and versioned if external tools are expected to consume it.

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

### Near term

1. Add unit tests and metric calibration fixtures.
2. Add `??` and `??=` policy/tests.
3. Improve coverage path matching and report unknown coverage.
4. Add a dedicated complexity documentation page.

### Medium term

1. Add configuration-file support.
2. Add `--top`, `--min-score`, and relative-path output.
3. Add SARIF and Markdown reports.
5. Add more coverage format adapters.

### Long term

1. Separate the analyzer into a reusable library project.
2. Add optional semantic/CFG complexity analysis.
3. Add parallel analysis and caching.
4. Add optional MSBuild integration.
5. Consider editor integrations as separate clients of the library.

## Guiding Principle

Use the score to direct engineering attention, not to create a number-only quality contest.

A useful implementation should make it easy to answer:

1. Which method is risky?
2. Is the risk caused by complexity, missing coverage, or both?
3. What source line should be inspected?
4. Did the score improve after the change?
5. Did the change introduce a new high-risk method?

