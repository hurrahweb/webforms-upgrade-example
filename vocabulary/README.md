# The vocabulary

A journey is one role, one task and one set of inputs. It is data, not code. Each step uses one of 15 actions and only
the names in `catalog.ts`. A program for each app (an adapter) turns a step into real clicks. So the new app's adapter can
be finished from this folder alone, without a look at the hidden journeys.

- `catalog.ts`: every screen, field, button, value, list, feed, service operation and saved fact.
- `journey.ts`: the shape of a journey and its steps.
- `validate.ts`: refuses a journey that uses any other word. Run `node vocabulary/validate.ts <folder>`.

## Example

```json
{
  "id": "issues/close-as-developer",
  "task": "A developer closes an issue",
  "role": "developer",
  "kind": "normal",
  "steps": [
    { "do": "open", "on": "issue", "issue": "Login fails" },
    { "do": "choose", "on": "issue", "field": "Status", "option": "Closed" },
    { "do": "press", "on": "issue", "button": "Save" },
    { "do": "read", "on": "issue", "field": "Status" },
    { "do": "read", "on": "issue history", "list": "Changes" }
  ]
}
```

## Actions

| Action | What it does |
|---|---|
| `open` | Goes to a screen by its address, or to a tab of the open page. It names the project, issue, user, milestone or query. |
| `fill` | Types into a text, rich text or date field. An empty string clears it. |
| `choose` | Picks one or more options. |
| `tick` | Sets a checkbox. |
| `tick row` | Sets the checkbox of one row in a list. |
| `attach` | Puts a file from the seed into a file field. |
| `press` | Presses a button or a link, on the screen or in one row. `answer` accepts or declines the question that follows. |
| `download` | Presses a button that returns a file, and records the file. |
| `read` | Records a value, a field's content or a whole list. |
| `read options` | Records the options that a field offers. |
| `read button` | Records whether a button is there and can be pressed. |
| `read mail` | Records the emails that a user received since the journey began. |
| `open mail link` | Opens the link in the user's newest email. |
| `fetch feed` | Requests an RSS or Atom feed and records its items. |
| `call service` | Calls the web service and records the answer. |

## What is recorded without a step

After every step the recorder writes:

- the screen reached, or that access was refused
- each message shown, with any question that a `press` had to answer
- each saved fact that was added, changed or removed
- whether a script typed as input ran

A visible value is recorded only when a step reads it.

## Rules

- **Records are named, not numbered.** Both apps give their own ids. `{ "missing": true }` is a record that does not exist.
  `{ "badId": "abc" }` is a bad id typed into the address.
- **Dates count from today:** `{ "days": 7 }`. Long text is `{ "repeat": "x", "times": 501 }`. The number that an app gave to an
  issue is `{ "issueId": "<title>" }`.
- **An option of `""` means that nothing is chosen.** `fixedOptions` in `catalog.ts` lists the options that do not come from the data.
- **Every role except `visitor` signs in before the first step.** A journey about signing in uses `visitor`.
- **A stale record needs two people.** Give the journey a `secondRole` and mark that person's steps with `"window": "second"`.
- **A custom field is `custom: <name>`.** The seed defines the names.
- **`on` names the part of the page.** The grid of issues is `issue results` on each page that shows it. The new project
  wizard uses the screens of project administration, for example `project statuses`.
- **`download` and `Sort by` buttons:** a download is never pressed with `press`. A `Sort by` button needs its list but no row.

## Changing it

The vocabulary is fixed when the hidden journeys are encrypted. After that, a new word is a change to the test, so it
needs an entry in `DIFFERENCES.md`.
