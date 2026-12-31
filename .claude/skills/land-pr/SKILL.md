---
name: land-pr
description: Verify the merge gate for a PR head, completed checks, required jobs, and reviews. Use when checking whether a PR is ready to merge.
allowed-tools: Read, Grep, Glob, Bash
argument-hint: "<pr-number>"
---

# Land PR

Run the read-only gate and review its output:

```sh
bash .claude/skills/land-pr/scripts/merge-gate.sh <pr-number> [expected-head-sha]
```

The gate checks the PR head, pending or failing checks, and that exactly these required jobs passed: Hook Tests, Lint, Tests, and Windows App. It also reports review and inline comments for a person to read.

If any gate condition fails, stop and report it. Push, PR creation, and merge require the user's explicit instruction in the current session. The gate script itself never merges.
