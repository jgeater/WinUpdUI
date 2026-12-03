# Duplicate-Key Error Resolution Notes

## Issue
The configuration view previously used dictionary-based rendering in places where repeated lines could occur. Repeated keys could trigger:

`An item with the same key has already been added`

## Current Fix in WinUpdUI
The configuration rendering now uses two patterns:

1. **Key/value sections** continue to use `AddConfigSection(title, Dictionary<string,string>)`.
2. **Repeated-line sections** (for example Delivery Optimization Jobs) use `AddConfigBulletSection(title, IEnumerable<string>)` so duplicate lines are allowed and preserved.

## Why this works
- A dictionary requires unique keys.
- Delivery Optimization job output can repeat field/value rows across jobs.
- Rendering those rows as bullet lines avoids key collisions entirely.

## Additional hardening
- Delivery Optimization job separators are generated as unique text per job.
- Parsing behavior for job status avoids appending `(not set)` to separator rows.

## Verification
1. Open **Configuration**.
2. Load configuration repeatedly.
3. Confirm **Delivery Optimization Jobs** renders every job and no duplicate-key exception appears.

## Maintenance guidance
If a new section can contain repeated lines, prefer `AddConfigBulletSection` over dictionary-based rendering.
