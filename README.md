# WebForms upgrade example

One old ASP.NET WebForms app, moved to modern .NET, with recorded evidence of what stays the same.

**Status:** the test is published. The new app is being built. It has its tables, and a migration that moves an old database into them.

## How the test works

1. The old app ran on a Windows machine. A program worked through 873 user journeys and recorded what each step showed and
   saved. It did this twice, and all 873 journeys gave the same result both times.
2. Before the new app was started, a random draw picked 262 of the 873 journeys (30%). They are in this repo in encrypted
   form. The build uses only the other 611.
3. When the new app is ready, the hidden journeys are opened and run on it once. That first result is published as it is.

A journey is one role, one task and one set of inputs. Together they cover seven kinds of user, refused access and bad input.
[MATCH.md](MATCH.md) says exactly what counts as a match.

## What is here

| Folder | Content |
|---|---|
| `journeys/` | The 611 visible journeys |
| `recordings/old-app/` | What the old app did in each visible journey, recorded on 2026-12-26 |
| `hidden/` | The 262 hidden journeys with their recordings (encrypted), the SHA-256 hash of the unencrypted file, and the counts for each role, kind and area |
| `split/` | The program that made the draw, and the public key that encrypted it |
| `vocabulary/` | The fixed words that every journey uses |
| `seed/` | The starting data: 12 users, 3 projects and 31 issues, all invented |
| `recorder/` | The programs that run a journey, record it and compare two recordings |
| `app/` | The new app: Blazor on .NET 11, with SQL in `app/Database/Scripts/` for its tables |
| `migration/` | Copies an old BugNET database into the new tables and proves that nothing is lost. See [its guide](migration/README.md) |
| `migration-tests/`, `smoke/` | The tests of the migration, and a check of the running app in Chrome |

`npm install`, then `npm run check` tests everything except the new app and the migration. It needs Node.js 24 or later. The workflow in
`.github/workflows/app.yml` shows how to build and test the rest, with the .NET 11 SDK and SQL Server.

## How to check that the hidden set did not change

`hidden/hidden.json.sha256` was committed before the first line of the new app. When the hidden set is published, its hash must
be the same. The file also holds a random value, so that nobody can test a guess against the hash before then.

The person who holds the key does not write the new app. This part rests on trust: a hash cannot prove that nobody
looked. Claude, an AI model, wrote the journeys and will write the new app, in separate sessions. The readable hidden journeys
will be removed from the build machine before the build starts.

## Credits and license

The old app is [BugNET](https://github.com/dubeaud/bugnet), an open source issue tracker, in the copy at
[feliperomero3/bugnetapp](https://github.com/feliperomero3/bugnetapp), commit `a09723a61220020cace292e319facd2b9662ed66`.
Thanks to its authors. This repo does not contain its source. It is not connected with the BugNET project or endorsed by it.

BugNET is under the Microsoft Public License (MS-PL), and so is this repo. See [LICENSE](LICENSE).
