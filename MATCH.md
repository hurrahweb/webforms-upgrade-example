# What counts as a match

Both apps start each journey from the same data (`seed/`), with the same date, in UTC and US English. A journey matches when
every step gives the same outcome in both apps. One different step makes the whole journey a difference.

## Compared after every step

- the screen that the person reached, or that access was refused
- each message shown, and any question that a button asked
- each saved record that was added, changed or removed, in neutral words such as "issue: closed"
- whether a script that somebody typed as input ran
- whether the page offers what the step names

A visible value, a list, an email, a downloaded file, a feed or an answer of the web service is compared when a step reads it.

## Not compared

- layout, colors, HTML and page addresses
- the design of the database
- issue numbers, times of day and one-time links: they are replaced with names such as `<today-3>` before the comparison
- the order of rows in an issue's history that were saved on the same day, because the old app shows them in no fixed order
- speed

`recorder/normalize.ts` and `recorder/outcome.ts` hold the exact rules.

## The date

Some results depend on the date, for example a calendar. The old app was recorded on 2026-12-26, so the new app runs
the journeys with that date.

## The result: two numbers

Both numbers come from the first run of the 262 hidden journeys, and both are always published together.

1. **Strict:** the journeys that match in every step. Every difference counts, also one that was made on purpose.
2. **With intended differences:** the strict matches, plus the journeys where a published rule covers every difference.

The goal is 99% for the second number, which allows two journeys with a difference that no rule covers.

The second number exists because the old app has faults that an upgrade should fix. In 28 of the 873 journeys it shows its
error page, or runs a script that somebody typed into a form. A new app that copies those faults would match better and be worse.

### Rules for an intended difference

- `DIFFERENCES.md` holds the rules. Each one is committed before the hidden journeys are opened. A rule added later does not
  count for the published result.
- A rule is general. It says what the old app does, what the new app does and why. It does not name a hidden journey. Example:
  "Where the old app shows its error page after bad input, the new app stays on the page and shows a message."
- A rule covers only the difference that it describes. Any other difference in the same journey still counts.
- The result lists each hidden journey that needed a rule, with the rule and both outcomes, so that a reader can disagree.

A later run is shown beside the first one, never in its place.
