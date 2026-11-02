# Examiq Demo 3.2 — interface and regression review

## Identity and interaction

The green brand palette is replaced with violet, graphite and a cool neutral canvas. The new vector ribbon mark is used in the Windows icon, sidebar, welcome screen, splash and installer. SVG sources are maintained in the project; no generated bitmap logo or external design dependency is needed.

The first screen opens directly to role selection, language and theme controls. Promotional panels were removed from dashboards. Hover feedback and short press/transition animations are restrained. Dialog content scrolls when instructions are long. Initial window dimensions take display resolution and scaling into account.

## Localization

English, Latvian and Russian UI translations share a platform-independent catalog. Search placeholders, picker choices, dynamic counters, errors, answer review, rules and previews are covered. Installer language selection includes EN/LV/RU, with localized welcome/completion text and artwork. The setup language becomes the initial app language only if the user has no saved preference. Author-entered questions, names, instructions and answers are preserved in their original language.

The installer Latvian pack originates from [jrsoftware/issrc](https://github.com/jrsoftware/issrc/blob/main/Files/Languages/Unofficial/Latvian.isl), credited in the file. This project adds the current compiler's missing messages, removes obsolete messages and fixes a missing uninstall-title parameter.

## Defects addressed

- Incorrect substring bounds in legacy question-count and score translations.
- Missing localization for advanced editor controls, picker choices, search and dynamic text.
- Untranslated notice text caused by a decorative prefix preceding translation.
- Active attempt lost when an invalid submission was rejected.
- Historical attempt title or start time changing when the live quiz or supplied DTO changed.
- Editing saved answers after the deadline; expired submissions now use the persisted draft.
- Invalid/foreign answer IDs, unsupported answer choices, duplicate choices and oversized short answers.
- Non-student invitation redemption and invalid invitation lifetimes.
- Duplicate assessment titles exceeding the title limit.
- Empty assessments being startable and invalid sampling after question deletion/import.
- Concurrent manual/timeout submission and a pending confirmation dialog surviving timeout.
- Option text lost when changing a question's format.
- Missing unsaved-change protection on the new-assessment form.
- New screens retaining old scroll positions; multi-answer selection now preserves its scroll position.
- Low-contrast hints and theme labels; missing native-language display of true/false options.
- Oversized initial windows on smaller displays.
- Unhandled exceptions escaping the common asynchronous button-operation wrapper.

## Verification scope

Automated checks cover demo persistence, grading and snapshot consistency, variants, invitations, deadlines, invalid input and catalog integrity. Existing API unit tests are retained. Manual Windows review covered EN/RU landing screens, RU teacher overview, EN editor and LV settings/library. Previous mixed-format grading and review scenarios remain covered by tests.

This is a demo review, not a guarantee that no defects remain. It does not certify production GDPR/security operations, 100-user load, live Entra/MFA, backup restoration or mobile platforms. The advanced editor continues to use the local demo domain; production API capabilities are unchanged.
