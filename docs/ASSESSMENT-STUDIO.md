# Assessment Studio 3.1

## Local demo workflow

1. Open **Explore the demo → Teacher / Observer** (or either administrator role).
2. Open **Tests → Create assessment**. Set title, time and attempt limits. A new assessment has no prefilled questions.
3. In **Questions**, create questions and select their answer key. Save each question. Search, duplicate, reorder or delete questions from this workspace. Existing Excel import remains available.
4. In **Rules & access**, edit instructions, time limit, attempts and invitation requirement. Optionally shuffle questions, shuffle choice answers or draw a random sample from the question bank. Save rules explicitly.
5. **Preview** displays the saved questions without creating a student attempt or result.
6. Create a one-time invitation when required. Switch to Student, redeem the code, confirm instructions and begin. An open assessment only requires entering the Student workspace.
7. Review scores and answers. Staff can search results, select a period, sort by score, open individual demo attempts and export filtered rows to Excel/CSV.

## Question formats and grading

- Single choice: four answer options, one correct option.
- Multiple answers: four options; the selected set must match the complete answer key. No partial credit.
- True/false: two options, one correct option.
- Short answer: one accepted text value, case-insensitive, with outer whitespace ignored. No fuzzy matching or manual grading.

Each question is worth one point. Results report correct questions out of the total, as required by the original specification. The original six-column Excel format imports single-choice questions. Other formats can be created in the editor.

## Variants and data integrity

Sampling and shuffling happen once at attempt creation. Question text, option order, question type and the corresponding answer key are stored in the attempt snapshot. Editing, reordering or deleting bank questions does not change an active attempt's grading or submitted results. Active drafts and rules persist in SQLite across restarts.

Duplicating an assessment creates independent question identifiers and copies rules. It does not copy invitations, attempts or results. Empty assessments cannot be started. The existing stored workspace is preserved; a mixed-format example is added once without replacing user content.

## Architecture and server boundary

`DemoWorkspace.Authoring.cs` owns local authoring, variant generation and grading behavior; `DemoWorkspaceStore` persists snapshots. `ClientContracts` holds transport records with backward-compatible optional fields. `IAssessmentGateway` separates demo reads from existing HTTP API reads. Presentation is divided into authoring, library, results and shared presentation files.

Advanced authoring is currently **local demo functionality**. The existing server API still supports its original single-choice/Excel workflows. Connecting an API address does not upload local demo tests or automatically add advanced authoring endpoints. A future server implementation must add authenticated authoring contracts, validation, ownership, migrations and server-side variant creation/grading; the domain records and local reference behavior are available to implement that contract. Microsoft identity, MFA, shared data, backups, retention and a real multi-user deployment are not simulated as live services.

The Teacher role has authoring access in the local demo, as requested. Production Teacher permissions have not been widened: institution authorization remains enforced by the API.

## Design references

The editor separates Questions, Rules & access and Preview. Its question/answer-key workflow was informed by the official [Moodle question documentation](https://docs.moodle.org/405/en/Questions) and [Google Forms quiz documentation](https://support.google.com/docs/answer/7032287?hl=en). The implementation and visual layout are specific to this native Windows application.
