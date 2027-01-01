# Migration

Copies an old BugNET database into the new tables. It only reads the old database.

```bash
export OLD_DATABASE="Server=...;Database=BugNET;..."
export NEW_DATABASE="Server=...;Database=IssueTracker;..."
dotnet run --project migration -- migrate --time-zone America/New_York --keys /srv/issue-tracker/keys --report report.md
```

1. Stop the old app, and make a backup.
2. Create an empty database for the new app.
3. Run the command. It makes the tables itself.
4. Read the report. It lists every row that was not copied or that lost a link, with the reason. It names users and issues, so keep it private.

- **It stores everything or nothing.** All rows go in with one transaction. Before the commit, it compares the row count of every table
  and the value of every column with the old database. One difference cancels the whole run.
- **It stops before it copies** when a person must decide something, for example about rows of a user who no longer exists. The report says what to do.
- `compare` in place of `migrate` compares both databases again later.
- `--time-zone` is the time zone of the old server, because the old app stores local time and the new app stores UTC.
- `--keys` is the folder of the keys that encrypt the mail and directory passwords. The new app needs the same folder. Back it up.
- Files that the old app keeps on disk are not moved. The new tables hold their names.
- The old version must be the last one. The old installer can update an older database. The old server must be SQL Server 2012 or later.

## Tests

`TEST_SQL` is a connection string without a database, for a login that may create databases. The tests make throwaway databases and remove them.

```bash
dotnet run --project migration-tests
```

The tests download two scripts of the old installer from the pinned commit and check their hashes. They load the data of `seed/` into the
old tables, set that database to read-only, migrate it, and compare the result with the facts that the journeys start from. A second
database holds faults on purpose: duplicates, dead links, rows of missing users, and times in the hour that happens twice.
