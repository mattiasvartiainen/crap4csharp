# crap4csharp usage guide

This guide is bundled with the tool. Run `crap4csharp --help` for the option
reference, `crap4csharp --examples` for commands, or `crap4csharp --guide` to
display this complete guide.

## Examples

Analyze a whole solution as a baseline, running only the test project relevant
to the code under review:

```bash
crap4csharp --solution Company.sln \
  --test-project tests/Orders.Tests/Orders.Tests.csproj
```

After editing code, analyze changed files in the production project and collect
fresh coverage from its relevant test project:

```bash
crap4csharp --project src/Orders/Orders.csproj --changed \
  --test-project tests/Orders.Tests/Orders.Tests.csproj
```

Narrow changed-file analysis to a particular source file with a positional path
filter:

```bash
crap4csharp --project src/Orders/Orders.csproj \
  src/Orders/OrderService.cs --changed \
  --test-project tests/Orders.Tests/Orders.Tests.csproj
```

Use an existing Cobertura report instead of running tests:

```bash
crap4csharp --project src/Orders/Orders.csproj \
  --coverage TestResults/coverage.cobertura.xml
```

Calculate complexity without coverage:

```bash
crap4csharp --project src/Orders/Orders.csproj --skip-tests
```

## Baseline, edit, and rerun

1. Start with a clean Git working tree, or note any existing changes you do not
   want included. `--changed` selects all staged and unstaged tracked changes
   and untracked, non-ignored C# files; it is not limited to changes since the
   previous analysis.
2. Run a baseline over the solution without `--changed`. Select the test
   project or projects that cover the code you plan to change. Keep the report
   output if you want to compare it with the next run.
3. Edit and save the method or methods.
4. Rerun with `--changed`, selecting the production project and the same
   relevant test project or projects. Add a positional path filter if you want
   to restrict analysis to a particular source file.

The tool does not automatically retain or compare baseline reports.

## What gets selected

- `--changed` selects source files, not individual methods. Every executable
  unit in each selected file is reported, including unchanged methods, local
  functions, lambdas, and anonymous methods.
- `--test-project` runs the full test suite in each selected test project to
  collect fresh Cobertura coverage. Repeat the option to run multiple projects.
  Test-level filtering is not supported.
- Selecting test projects controls which tests run for coverage; it does not
  change which production source is analyzed. Use `--project` to restrict
  source analysis to a production project.
- Without `--test-project`, the default test command runs from the selected
  analysis root and may run all tests in that project or solution.
- `--test-project` cannot be combined with `--skip-tests`, `--coverage`, or
  `--test-command`.

## Coverage and scores

Cobertura data is required for numeric CRAP scores, but not for cyclomatic
complexity. With `--skip-tests` and no `--coverage` report, the tool still
reports complexity while coverage and CRAP scores are `N/A`. Unknown scores are
not checked against the CRAP threshold.

When a numeric coverage value is available, the score is:

```text
CRAP = CC² × (1 - coverage)³ + CC
```

`CC` is cyclomatic complexity, and coverage is the covered-line fraction for
the executable unit.
