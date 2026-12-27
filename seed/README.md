# The starting data

Every journey starts from this data. `seed.json` is written by hand, in the words of `vocabulary/catalog.ts`.

- Every person signs in with the password in `password`. `signInAs` says who signs in for the role that a journey names. The
  first name is the usual one. The second name is for a journey that needs two people.
- `paul.marsh` waits for approval and `lena.ford` is locked out, so neither can sign in. `nina.cole` is in no project.
- `{ "days": -3 }` is three days before the day of the load, in UTC. The data is never old.
- A field that is absent is empty, zero or false. `expectedFacts` in `seed.ts` writes out every value.
- A comment, an attachment and a time entry each add a history row, because the old app does. `seed.json` lists only the other rows.
- An issue link of kind `parent` goes from the parent to the child.
- `files/` holds the attachments. Their sizes and hashes are facts, so `.gitattributes` stops git from changing their line ends.

| Project | Access | What it is for |
|---|---|---|
| Online Store | Public | Every role, every kind of custom field, defaults, saved queries, votes, and more than one page of issues |
| Warehouse | Private | Refused access, a required custom field, no defaults |
| Staff Handbook | Public | Attachments and votes off, a role that new users get |

An app passes when it loads this data and reports exactly the facts of `expectedFacts`. The reader of each app leaves out
`password works`, because no table says it. The browser tests sign in as each person instead.
