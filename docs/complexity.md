# Complexity Contract

`crap4csharp` uses a syntax-based cyclomatic complexity metric. It does not
build a Roslyn semantic model or control-flow graph. The syntax-based approach
keeps analysis fast, deterministic, and usable when a project cannot be
compiled. The trade-off is that the result is a documented approximation of
execution-path complexity rather than a compiler-derived control-flow metric.

## Base score

Every analyzed method starts with a complexity of `1`.

The analyzer then adds one for each counted decision construct in the method's
body. The count is based on syntax, not on whether a branch is reachable or
whether the compiler can simplify an expression.

## Counted constructs

The following constructs add one point each:

- `if` statements.
- `for`, `foreach`, `while`, and `do` loops.
- `catch` clauses.
- Conditional expressions (`?:`).
- Each non-default `switch` case label.
- Each switch-expression arm, including the discard arm.
- Logical `&&` and `||` operators.
- Null-coalescing (`??`) and null-coalescing assignment (`??=`).
- Pattern `and` and `or` combinators.
- `when` guards on switch-expression arms.
- Exception filters (`catch (...) when (...)`).

Pattern syntax does not add an extra point by itself. Relational patterns,
property patterns, constant patterns, and `not` patterns are predicates within
the containing branch. The `if`, switch case, or switch-expression arm that
contains them is counted instead. Pattern `and` and `or` are counted because
they represent additional boolean combinations within that predicate.

## Nested executable bodies

Local functions and lambdas are not folded into the complexity of the method
that contains them. Their bodies are not reported as separate methods by the
current analyzer. This prevents a nested implementation detail from changing
the containing method's score or being counted twice.

Async and iterator syntax does not add points by itself. Only the explicit
decision constructs in the source are counted; generated state-machine code is
outside the analyzer's input.

## Examples

```csharp
int Plain() => 1;                                  // CC = 1
int Branch(bool value) => value ? 1 : 0;            // CC = 2
int Combined(bool a, bool b) => a && b ? 1 : 0;     // CC = 3
string Fallback(string? value) => value ?? "none";  // CC = 2
```

The `Combined` example is `1 + 1` for `&&` plus `1` for `?:`, so its score is
`3`, not `4`.

## Stability requirement

Changes to this contract change CRAP scores. Any change to the counted syntax
must update this document and add or adjust calibration tests before it is
merged. The tests in `crap4csharp.tests/ComplexityWalkerTests.cs` are the
executable reference for the current contract.
