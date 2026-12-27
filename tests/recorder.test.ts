import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Journey } from '../vocabulary/journey.ts';
import type { Fact } from '../seed/seed.ts';
import { normalizeText } from '../recorder/normalize.ts';
import { compareRecordings, factChanges, type Recording } from '../recorder/outcome.ts';
import { Absent, runJourney, type App, type Person } from '../recorder/run.ts';

const names = { today: new Date(Date.UTC(2026, 11, 26)), issues: new Map([['STORE-12', 'Cart is empty']]) };

test('normalizing hides what differs between two runs', () => {
    const cases: [string, string][] = [
        ['Changed STORE-12 on 12/25/2026 4:05 PM', 'Changed STORE-<Cart is empty> on <today-1> <time>'],
        ['Due 2027-01-02', 'Due <today+7>'],
        ['Saturday, December 26, 2026', '<today+0>'],
        ['http://localhost:59847/Issues/IssueDetail.aspx?id=12', '<site>/Issues/IssueDetail.aspx?id=<Cart is empty>'],
        ['http://localhost:59847/Account/PasswordReset?token=abc', '<link>'],
        // typed text stays: no such issue, no such day, and a day far away
        ['UTF-8 and 13/45/2026 and 1/1/1753', 'UTF-8 and 13/45/2026 and 1/1/1753'],
    ];
    for (const [text, expected] of cases) assert.equal(normalizeText(text, names), expected);
});

test('a changed record is one change, and other records are added or removed', () => {
    const status = (name: string, closed: boolean): Fact => ({ fact: 'status', project: 'Online Store', name, closed });
    const comment: Fact = { fact: 'comment', text: 'Hello' };
    assert.deepEqual(factChanges([status('New', false), status('Done', true)], [status('New', true), comment, comment]), {
        added: [comment, comment], removed: [status('Done', true)],
        changed: [{ fact: 'status', project: 'Online Store', name: 'New', from: { closed: false }, to: { closed: true } }],
    });
    assert.equal(factChanges([comment], [comment]), undefined);
});

test('a comparison names the journey, the step and the part that differ', () => {
    const recording = (screen: string, ids = ['a']): Recording => ({ app: 'old', today: '2026-12-26', journeys: ids.map(id => ({ id, steps: [{ screen: 'home' }, { screen }] })) });
    assert.deepEqual(compareRecordings(recording('issue'), recording('issue')), []);
    assert.deepEqual(compareRecordings(recording('issue'), recording('error')), [{ id: 'a', step: 2, what: 'screen', first: 'issue', second: 'error' }]);
    assert.deepEqual(compareRecordings(recording('issue', ['a', 'b']), recording('issue')), [{ id: 'b', what: 'journey', first: 'recorded', second: 'not recorded' }]);
});

test('history rows of one day match in any order, and other lists do not', () => {
    const recording = (result: object[]): Recording => ({ app: 'old', today: '2026-12-26', journeys: [{ id: 'a', steps: [{ screen: 'issue', result: result as never }] }] });
    const row = (day: string, item: string) => ({ 'Date modified': day, 'Item changed': item });
    const [owner, status, older] = [row('<today+0> <time>', 'Owner'), row('<today+0> <time>', 'Status'), row('<today-1> <time>', 'Owner')];
    assert.deepEqual(compareRecordings(recording([owner, status, older]), recording([status, owner, older])), []);
    assert.equal(compareRecordings(recording([owner, status, older]), recording([older, owner, status])).length, 1);
    assert.equal(compareRecordings(recording([owner, status]), recording([owner, owner])).length, 1);
    assert.equal(compareRecordings(recording([{ Title: 'a' }, { Title: 'b' }]), recording([{ Title: 'b' }, { Title: 'a' }])).length, 1);
});

function fakeApp(act: Person['act']): App & { finished: number } {
    let saved = 0;
    const person: Person = { act, look: async () => ({ screen: 'home', messages: [], scriptRan: false }), mayHaveSaved: () => { saved++; return true; } };
    return {
        name: 'fake', finished: 0, start: async () => ({ first: person }), async finish() { this.finished++; },
        facts: async () => [{ fact: 'counter', value: saved }], names: async () => names,
    };
}
const journey = (steps: unknown[]): Journey => ({ id: 'x', steps } as unknown as Journey);
const [read, press] = [{ do: 'read', on: 'home', value: 'Notice' }, { do: 'press', on: 'home', button: 'Search' }];

test('a journey continues after a read that finds nothing, and stops at any other absent part', async () => {
    const app = fakeApp(async () => { throw new Absent('it'); });
    const result = await runJourney(app, journey([read, press, read]));
    assert.equal(result.steps.length, 2);
    assert.equal(result.stoppedAt, 2);
    assert.equal(result.steps[1].absent, 'it');
    assert.equal(result.steps[0].facts?.added?.length, 1);
    assert.equal(result.failure, undefined);
    assert.equal(app.finished, 1);
});

test('an error of the recorder is a failure, never an outcome', async () => {
    const app = fakeApp(async () => { throw new Error('browser closed'); });
    const result = await runJourney(app, journey([press]));
    assert.match(result.failure!, /step 1: browser closed/);
    assert.equal(app.finished, 1);
});
