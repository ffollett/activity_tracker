# Quiet timeline and hour view

Approved 2026-09-17. Raw SQLite rows stay unchanged.

## Collapse (list view)

- Consecutive records with duration **≤ 15 seconds** (two or more) become one expandable **Quick switches** row.
- The collapsed label shows **aggregate duration** and window count.
- A record **> 15s** always stands alone and breaks a burst.
- A single short hop between two long rows stays a normal row (nothing to expand).
- The live last record can grow; after it exceeds 15s it leaves any burst.
- Search matches titles/notes inside a burst and still shows that group.
- Notes attach to a real window row (expand first). Burst rows are not note targets.
- Do not delete or skip writing short hops.

## Hour view

- One row per clock hour that has activity.
- Horizontal bar: **apps** left → right by time spent, **longest first**, width proportional to time in that hour.
- Window titles stay in the list view, not the bar.

## Out of scope

- Settle-before-write, deleting shorts, LLM labeling of bursts.
