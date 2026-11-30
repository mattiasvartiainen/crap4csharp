# crap4csharp usage guide

This guide is bundled with the tool. Run `crap4csharp --help` for the option
reference, `crap4csharp --examples` for commands, or `crap4csharp --guide` to
display this complete guide.

## Examples

Save a whole-solution baseline, running only the test project relevant to the
code under review:

```bash
crap4csharp --solution Company.sln --update-baseline \
  --test-project tests/Orders.Tests/Orders.Tests.csproj
```

After editing code, compare changed files in the production project with that
baseline and collect fresh coverage from its relevant test project:

```bash
crap4csharp --project src/Orders/Orders.csproj --changed \
  --baseline .crap4csharp-baseline.json \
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

Preview a changed-code run before executing its test project:

```bash
crap4csharp --project src/Orders/Orders.csproj --changed --plan \
  --test-project tests/Orders.Tests/Orders.Tests.csproj
```

The preview lists executable units in the selected source files, the test
scope, and the command that would run. It does not run tests, collect coverage,
compare or update a baseline, or write report files. `--changed` selects whole
files, and each selected test project currently runs its full suite without a
test filter. It also warns that an actual test run clears the existing
`.crap4csharp-test-results` directory first. Plan output is plain text,
including when `--format json` is set.

## Baseline, edit, and rerun

1. Start with a clean Git working tree, or note any existing changes you do not
   want included. `--changed` selects all staged and unstaged tracked changes
   and untracked, non-ignored C# files; it is not limited to changes since the
   previous analysis.
2. Save a baseline over the solution without `--changed`. Select the test
   project or projects that cover the code you plan to change:

   ```bash
   crap4csharp --solution Company.sln --update-baseline \
     --test-project tests/Orders.Tests/Orders.Tests.csproj
   ```

   By default this writes `.crap4csharp-baseline.json` in the current directory.
   Use `--baseline <file>` to choose a different snapshot path. Commit the file
   if it should be shared with teammates or CI.
3. Edit and save the method or methods.
4. Rerun with `--changed`, the same relevant test project or projects, and the
   saved baseline:

   ```bash
   crap4csharp --project src/Orders/Orders.csproj --changed --plan \
     --baseline .crap4csharp-baseline.json \
     --test-project tests/Orders.Tests/Orders.Tests.csproj

   crap4csharp --project src/Orders/Orders.csproj --changed \
     --baseline .crap4csharp-baseline.json \
     --test-project tests/Orders.Tests/Orders.Tests.csproj
   ```

   Add a positional path filter if you want to restrict analysis to a particular
   source file.

The baseline comparison reports regressions to stderr, preserving JSON output on
stdout. A new executable unit fails only if its score exceeds `--threshold`;
an existing unit fails if its score increases. Pre-existing high scores that do
not increase are allowed. Unknown coverage is not treated as zero and is not
compared numerically. Without `--baseline`, the regular threshold check applies
to every analyzed unit.

Removed units are not reported as regressions; comparison only evaluates units
present in the current analysis scope.

Saving a baseline records the current report without applying the threshold
gate, so existing high scores can become the accepted starting point.

Paths are stored relative to the Git repository root when the analyzed source
is inside a repository, so a baseline captured from a solution can be compared
with a later run rooted at one of its production projects. Outside Git, paths
are relative to the analysis root.

Use `--baseline <file> --update-baseline` to replace a custom snapshot, or run
`--update-baseline` alone to replace the default snapshot. Do not use
`--update-baseline` with `--changed`: that would overwrite the full snapshot with
only the changed-file results.


## What gets selected

- `--changed` selects source files, not individual methods. Every executable
  unit in each selected file is reported, including unchanged methods, local
  functions, lambdas, and anonymous methods.
- `--test-project` runs the full test suite in each selected test project to
  collect fresh Cobertura coverage. Repeat the option to run multiple projects.
  Test-level filtering is not supported.
- `--plan` previews the executable units in the selected source files and the
  test command(s) that would run. It is read-only; baseline comparison and
  report generation are skipped.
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
