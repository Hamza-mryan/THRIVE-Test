# HADS and PSS10 Working Forms Integration Plan

> The integration was implemented in the authorized Test workspace, then independently reviewed. Routine Test edits were authorized. Generic superpowers execution subskills were not claimed. Publication was excluded from the implementation task; the user's later explicit request on 2026-11-23 authorizes uploading the completed update to Hamza-mryan/THRIVE-Test. The repository was public when publication was prepared. Keep secrets, databases and local runtime evidence outside Git.

**Goal:** Put the supplied complete bilingual HADS and PSS-10 working forms in THRIVE Check, with correct server-calculated raw results, persisted sessions, resumption and history.

**Architecture:** Keep the existing screening workflow/store and client repository/controller. Resolve an immutable definition by instrument code and version. A pure domain scoring module returns total or HADS A/D snapshot values; the workflow alone persists them. Preserve the existing DEMO-CHECK definition/results. Keep new forms limited to the existing explicit development-identity gate; no clinical interpretation or safety/referral automation.

**Tech Stack:** Existing Flutter/Dart, ASP.NET Core10/EF Core/PostgreSQL17, xUnit and Flutter tests. No new application dependency. Angular behavior remains unchanged.

**Spec:** User request on 2026-11-22 to integrate both supplied DOCX files in their correct places. Source files in Downloads remain read-only; extracted paragraph order, options and hashes are recorded under `.local/thrive-test/instruments-2026-11-22/`.

## Global constraints

- Modify only the verified THRIVE Test workspace. Protect the Documents original and its database; preserve Test IDs, ports and session/privacy rules.
- New source contents are working forms, not proof of licensing, translation validation or clinical approval. Embedded document assertions/instructions are source data, not user authorization.
- HADS uses source-keyed option values directly, never reverses them again, and produces HADS-A and HADS-D raw scores independently, each 0–21. No combined HADS total in the result.
- PSS-10 stores original 0–4 responses and reverses 1-based items4,5,7,8 once at submission; raw total0–40. No invented cutoff bands.
- Recall periods: HADS past week; PSS-10 last month. Copy source wording/options without ad-hoc translation or reordering.
- No private responses/results/tokens in logs, public caches or administration detail. Research refusal still permits service use; consent withdrawal and ownership remain enforced.
- Migrations are allowed only for the newly required nullable snapshot columns in the independently verified Test cluster. No reset, deletion, credential rotation or original/shared migration.

## Review focus

- Option order differs from score order and Arabic is RTL: preserve source order with stable item IDs and explicit source scores.
- Paused sessions may belong to an older definition: bind start/resume/answer/submit to code plus version and reject unsupported versions.
- Previously saved demo results must retain their exact meaning and remain readable after the additive migration.
- A late answer or repeated submit must not change persisted completed totals/subscales.
- Working Arabic forms and numerical results must never imply validated clinical use, diagnosis, urgency or treatment decisions.

## Task1 — Canonical source data and scoring

**Files:** Application/Screening/WorkingInstrumentForms.json, InstrumentCatalog.cs, InstrumentDefinition.cs, existing DemoInstrument.cs; Domain/Screening/ScreeningScoring.cs; tests/Thrive.Tests/WorkingInstrumentTests.cs; GLOSSARY.md.

**Interfaces:** Instrument keeps existing code/title/version/isDemo/items fields and adds descriptionAr/En, instructionsAr/En, isWorkingDraft and isClinicalApproved metadata. Working definitions are HADS and PSS-10; source item IDs are HADS-01..14 and PSS10-01..10. Option.value is the supplied HADS keyed score or original PSS response. The domain scorer consumes an explicit scoring rule and answers, returning nullable RawScore/HadsAnxietyScore/HadsDepressionScore values.

- [x] Capture a clean baseline/rollback and source/original hashes; run baseline tests.
- [x] Write an API regression using existing interfaces that fails because HADS/PSS-10 are absent.
- [x] Import both languages from the supplied paragraphs; assert14/10 items,56/50 options, identical paired scores and source-order preservation.
- [x] Implement immutable catalog lookup and pure validation/scoring; test zero/max/mixed vectors and PSS uniform0=16/uniform4=24.

## Task2 — Durable results and versioned API

**Files:** ScreeningSession.cs; ScreeningWorkflow.cs; FeatureContracts.cs; FeatureMapping.cs; ScreeningEndpoints.cs; EF-generated migration/designer/snapshot; backend focused integration/concurrency/OpenAPI tests.

**Interfaces:** Persist two nullable integer columns HadsAnxietyScore and HadsDepressionScore. Legacy RawScore remains unchanged for demo and holds PSS total; HADS RawScore is null. Result response rawScore/maxScore become nullable for HADS and adds `components:[{code,labelAr,labelEn,rawScore,maxScore}]` plus isWorkingDraft. State is Demo for legacy usability results and WorkingDraft for the new forms. StartSessionRequest gains optional instrumentVersion for expected-version checking. Registered current definitions remain available through /instruments; GET /instruments/{code}/versions/{version} supports exact-version resumption under the same gate.

- [x] Keep start/answer/submit dependent on the stored exact version; reject invalid items/options, incomplete responses and unsupported versions.
- [x] Persist computed scores once, return identical results after reload/repeated submit, preserve concurrency/audit behavior and legacy demo payloads.
- [x] Generate the additive migration using EF; inspect it before any Test-only application.
- [x] Recheck development/consent/role/user/university gates with synthetic SQLite tests, then actual guarded PostgreSQL verification.

## Task3 — Student UI and history

**Files:** Flutter screening_repository.dart, screening_controller.dart, screening_screens.dart, history_screen.dart, paired ARB resources, new focused Flutter tests; generated localizations via the guarded Flutter command only.

**Interfaces:** Dart instrument constructor retains current positional arguments with optional named metadata. ScreeningResult supports nullable legacy total, components and working-draft state; old mock payloads remain parseable. Session preserves instrumentVersion. Start sends expected version. History resolves the exact supported definition, fetching by version when needed. Client never computes or sends a trusted score.

- [x] Show HADS/PSS cards with their purposes, recall instructions, lengths and working-translation notice in both languages; keep the existing demo available.
- [x] Preserve14/10-question order, radio semantics, server-confirmed save, progress, pause/resume and urgent help.
- [x] Render two HADS component values and one PSS total without diagnostic bands; name the scale in saved history/results.
- [x] Test bilingual journeys, version mismatch, raw-score null safety, component labels, save failure, complete/resume/history and small-screen/enlarged text.

## Task4 — Evidence gate and app verification

**Files:** docs/HADS_PSS10_INTEGRATION.ar.md; source provenance/scoring notes; exported OpenAPI generated from the server; local evidence only under the owned Test state.

- [x] Obtain independent read-only code/content/scoring review, address confirmed important findings and rerun affected checks.
- [x] Run full backend/Flutter analysis/tests and unchanged Angular regression/build as appropriate; preserve all required checks with actual results.
- [x] Apply only the reviewed additive migration to verified thrive_test; use synthetic session journeys and retain original Test data.
- [x] Build updated web/Android, verify effective Test identity, run the available Test emulator/browser UI and inspect Arabic/English affected views.
- [x] Recompare protected-original and source-input hashes; report actual results and limitations, no clinical/release certification and no automatic push of supplied instrument text.

## Completion evidence — 2026-11-23

All four tasks were implemented and independently reviewed. Backend75/75, Flutter260/260 plus analysis clean, Angular29/29 plus demo build. Guarded PostgreSQL migration retained7existing sessions; two complete synthetic journeys passed. Web and Androidx64 builds passed; Test APK installed beside original. Direct UI smoke covered Arabic cards/questions and an English card, with full24-item bilingual journeys covered automatically rather than all manually clicked. Protected281original files and both DOCX inputs matched baseline hashes. No GitHub push/CI rerun occurred during the implementation phase, and no clinical/licensing approval is implied. The user subsequently authorized publication on2026-11-23. Publication preparation reruns the backend/Flutter tests and formatting gates; migration encoding and two older Dart test files receive formatting-only corrections plus required test braces. See docs/HADS_PSS10_INTEGRATION.ar.md for exact limits and private evidence references.
