import assert from 'node:assert/strict';
import test from 'node:test';
import { oldDatabaseSql, unknownPermissions } from '../seed/old-database.ts';
import { loadSeed } from '../seed/seed.ts';

test('the old-database writer knows every permission', () => assert.deepEqual(unknownPermissions(), []));

test('the old-database writer finds every name in the seed', () => {
    const sql = oldDatabaseSql(loadSeed(), new Date('2027-01-04'));
    assert.ok(!/undefined|NaN/.test(sql));
    assert.equal(sql.match(/^INSERT dbo\.BugNet_Issues /gm)?.length, loadSeed().issues.length);
});
