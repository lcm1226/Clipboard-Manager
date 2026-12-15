# Repository operating instructions

This repository uses the Repository Operating Standard version declared in `.sot/bootstrap.yaml`.

## Repository-first cold start

1. Resolve live GitHub default branch and branch list.
2. Read `.sot/bootstrap.yaml` from the default branch; if absent, read the same path only from `sot/bootstrap`.
3. If neither exists, report `BOOTSTRAP_MISSING`; do not guess.
4. Validate repository identity, fallback, canonical branch, and declared SoT paths.
5. Read the declared AGENTS, manifest, SOT index, CURRENT_STATE, and ROADMAP from the canonical branch.
6. Reconcile them with live GitHub branch/PR/check/review mechanics before substantive planning or mutation.

## Authority and authorization

- live GitHub owns exact mechanics;
- bootstrap owns canonical-branch discovery and initial SoT paths;
- `.sot/manifest.yaml` owns machine-readable SoT mapping and managed-update opt-in policy;
- this file owns repository procedure and standing boundaries;
- `docs/SOT_INDEX.md` owns authority/lifecycle;
- `docs/CURRENT_STATE.md` owns current semantic state;
- `docs/ROADMAP.md` owns future ordering/acceptance intent;
- `.sot/verification.yaml` owns the repository-native verification declaration.

Same-class conflict is `SOT_CONFLICT`; local-only state is `LOCAL_UNPUBLISHED` or `UNVERIFIED`; material live-GitHub contradiction with CURRENT_STATE is `STATE_DRIFT`.

- The exact bootstrap declaration `UNVERIFIED` is a `PRE_ADOPTION` sentinel, not a ROS version. It never establishes version compatibility; adoption requires the actual trusted source declaration plus repository-bound bootstrap/manifest evidence and a deterministic structured authority snapshot whose digest is recomputed by the owner planner, plus fresh authorization.
- Version migration requires the trusted actual bootstrap `sourceVersion` to match the planner `fromVersion` and structured audit evidence before migration readiness.
- Keep tracked text valid UTF-8 and changes reviewable.
- Run `node .sot/ros-sot-verify.mjs` for ROS SoT changes.
- Run the product verification command `dotnet run --project tests/ClipboardManager.Tests/ClipboardManager.Tests.csproj -c Release` when it applies before reporting completion.
- Do not claim verification that was not actually executed.
- Do not commit, push, merge, delete branches, resolve review threads, manually run hosted Actions, perform private reads, or mutate external services without current authorization.
- Creating or modifying a workflow, or any commit/push known to trigger GitHub Actions automatically, counts as hosted Actions usage and requires fresh explicit authorization before the trigger-causing mutation. General implementation authorization does not imply approval to consume hosted Actions minutes or budget.
- Historical approvals and evidence are not automatically reusable authorization.

## Managed ROS update channel

- Managed ROS updates are opt-in through the trusted manifest.
- Only the exact current trusted manifest value `managed_update.mode: "pull_request"`, bound to the exact canonical head and manifest digest, may provide standing authorization for the managed-update coordinator to create a bounded ROS update branch, commit ROS-scoped migration changes allowed by a clean repository-bound audit, push the exact verified branch, and open an upgrade PR.
- Managed-update opt-in never authorizes branch deletion, fallback movement, provider/ruleset mutation, credentials, unrelated product/runtime mutation, source writeback, or external-service mutation.
- Managed-update opt-in never authorizes hosted GitHub Actions consumption. If the push or PR is known to trigger hosted Actions, or that fact cannot be established, stop until separate current authorization exists.
- A managed update requires a declared non-mutating repository-native verification command. Verification failure or inability to run blocks publication.
- Only an already merged trusted manifest with both opt-ins can authorize a qualifying routine automatic update under [ADR-0022](https://github.com/lcm1226/repository-operating-standard/blob/3d07450ac07d4c55fcd4b7bd6d9afa11b81e6de5/docs/decisions/ADR-0022-ROUTINE-UPDATE-AUTOMERGE.md). Adoption, consent changes, and other merges require separate exact-head authorization.

## Current-fact and projection convergence

- Each mutable current semantic fact MUST have exactly one canonical current locus within its owning current-state source. A second current-authority locus is SOT_CONFLICT even when both values match.
- Repeated current facts outside that locus MUST be either immutable historical provenance or derived non-authoritative projections. Historical values are excluded from current-value equality checks.
- Summaries, PR bodies, dashboards, handoffs, status reports, and non-canonical current-state prose are non-authoritative projections unless an owning authority explicitly classifies them otherwise. Readiness-critical projections must be checked against the canonical current locus after material candidate transitions and immediately before a dependent readiness claim.
- A material pre-merge candidate transition must re-read live GitHub READ-ONLY, identify affected mutable facts, converge authorized CURRENT_STATE meaning, check required projections, and establish NO_STATE_CHANGE, STATE_CONVERGED, STATE_DRIFT_REPORTED, or RECONCILIATION_BLOCKED before readiness. RECONCILIATION_REQUIRED is intermediate and blocks readiness.
- Parallel canonical writer preflight: before dependent readiness, verify complete exact open PR/base/head/diff evidence against live refs and canonical path ownership. Independent overlap needs one explicitly approved integration writer, an exclusive exact-scope lease, and serial semantic convergence. Preserve stack dependencies; overlap alone is not SOT_CONFLICT or STATE_DRIFT. This gate grants no mutation or merge authority.
- When current authorization covers both the candidate transition and mutation of the owning current-state source, bounded candidate-state reconciliation remains in the same workstream without a second approval solely because the transition made that source stale. This does not authorize PR-body mutation or unrelated mutation.

## State-transition convergence

Record the expected post-merge state in CURRENT_STATE in the same PR. Keep Status, Blockers, Next, and References as its four sections, and record completed changes in adjacent HISTORY.md as needed.

- The coordinator that causes a semantic state transition owns immediate CURRENT_STATE convergence at the same natural boundary when that bounded reconciliation is authorized.
- Authorization to merge an exact reviewed head includes exactly one bounded post-merge CURRENT_STATE correction only when the actual outcome differs from the merged PR wording and a stronger boundary does not require separate authorization.
- After merge, re-read live GitHub READ-ONLY. Do not report the merge transaction complete until the semantic outcome is NO_STATE_CHANGE, STATE_CONVERGED, STATE_DRIFT_REPORTED, or RECONCILIATION_BLOCKED.
- If reconciliation is excluded or unavailable and CURRENT_STATE becomes stale, report STATE_DRIFT in the same merge report and block dependent mutation. If SOT_CONFLICT, STATE_DRIFT_UNRESOLVED, or an equivalent fail-closed blocker prevents reconciliation, report that blocker and block dependent mutation.
- This merge authorization does not authorize unrelated docs cleanup, ROADMAP/architecture changes, review-thread mutation, branch deletion, manual Actions, private/provider reads, source writeback, or acceptance promotion.
- Keep live GitHub exact mechanics out of CURRENT_STATE as a second authority.
- Implementation merged/integrated state is distinct from operator/runtime acceptance; do not promote one into the other without evidence.
- A hosted workflow failure before a runner/job/test begins is HOSTED_WORKFLOW_PRE_RUNNER_FAILURE; it is neither repository test failure nor a PASS.

## Public exposure review

- Before first public exposure, confirm owner intent and inspect the refs/history, commit metadata and applicable PR/issue/attachment, wiki/Pages, Actions, release/package and LFS/submodule surfaces that will become public. Review secrets, personal/user data, private operational information and distribution rights. Current-tree scanning alone is insufficient.
- For an already-public destination, review the new diff/objects and changed public text/assets before their first public write. Reuse unchanged evidence; expand only for newly exposed content or materially invalidated evidence.
- For release assets, bind the exact source and build evidence to artifact name/size/digest, included runtime/dependencies/rights and exercised tests. After authorized publication, confirm public identity and anonymous download of the approved bytes. Report pending checks honestly; record signing/attestation status without assuming they are universally required.
- Keep redacted coverage/findings in existing approved evidence outside the exposed history; publish only a safe summary. Required unknowns, critical findings, stale bindings or missing authorization hold the affected publication. Record justified N/A and intentional public content explicitly.
- Recheck moving inputs and current authorization before the effect. A continuity verifier or scanner result is not complete exposure assurance or permission to publish. Known exposed credentials need authorized containment; no automatic history rewrite, deletion, visibility/security change or secret rotation.
