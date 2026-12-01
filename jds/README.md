# Job Descriptions (`jds/`)

Store as many target job descriptions as you need here. Local JD files (`*.local.md`) and generated cross-tables (`*.matrix.local.json`) are gitignored via `*.local.*` in `.gitignore`.

## How Multi-JD Switching Works (No Git Branches Needed)

- All your completed practice reps live in a single unified `practice-log.local.json` keyed by `drillId`.
- Each JD has its own raw file (`jds/<name>.local.md`) and coverage matrix (`jds/<name>.matrix.local.json`).
- Switching active JD with `pd jd use <name>` changes the lens (`pd status` coverage, readiness %, and gaps) without touching Git branches and without losing any practice history.

## Commands

```bash
pd jd add backend-senior path/to/jd.md
pd jd list
pd jd use backend-senior
pd jd gaps
```

## Matrix Schema

See `example-jd.matrix.json` for the exact JSON structure expected by `pd status` and `pd jd gaps`.
