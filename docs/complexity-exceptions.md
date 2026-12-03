# Cyclomatic Complexity Exception Register

Record methods whose explicit control flow warrants keeping cyclomatic
complexity above 10.

## Rules

- Prefer named private helpers when they make the flow easier to audit. Keep
  deterministic ordering, payload semantics, and allocation behavior intact.
- Require exact 100% of reported lines, branch outcomes, and executable methods
  in Release and ReleaseLean. Verify raw coverage from the checkout under review
  and address gaps without exclusions or disabled checks.
- Harden tests or refactor immediately when CRAP exceeds 30. Rerun coverage and
  CRAP analysis for any changed exception. List active exceptions by complexity,
  highest first.

## Active exceptions

1. **`ChronicleHashChronicler.WriteLeafValue<T>(ref T, LeafKind)` (13).**
   `GetLeafKind` validates the type before dispatch. Keeping the primitive and
   enum writes together makes the hash byte mapping auditable and avoids boxing,
   reflection, and delegate dispatch. Revisit if a leaf kind is added, coverage
   drops, or a simpler allocation-free flow keeps the mapping explicit.
   [Implementation](../src/Chronicler/Hashing/ChronicleHashChronicler.cs)
