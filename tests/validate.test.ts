import assert from 'node:assert/strict';
import test from 'node:test';
import type { Journey, Step } from '../vocabulary/journey.ts';
import { actions, checkAll, checkJourney } from '../vocabulary/validate.ts';

const journey = (steps: unknown[], more: object = {}) =>
    ({ id: 'issues/example', task: 'Example', role: 'developer', kind: 'normal', steps, ...more });
const problemsOf = (step: unknown, more?: object) => checkJourney(journey([step], more));

// one valid example of each action, also checked by the compiler
const examples: Step[] = [
    { do: 'open', on: 'issue', issue: 'Login fails' },
    { do: 'open', on: 'issue', issue: { badId: 'abc' } },
    { do: 'open', on: 'query', project: 'Website' },
    { do: 'open', on: 'query', project: 'Website', query: { missing: true } },
    { do: 'fill', on: 'issue', field: 'Title', with: { repeat: 'x', times: 501 } },
    { do: 'fill', on: 'issue', field: 'Due date', with: { days: 7 } },
    { do: 'fill', on: 'issue', field: 'custom: Browser', with: '' },
    { do: 'choose', on: 'issue', field: 'Status', option: 'Closed' },
    { do: 'choose', on: 'query', field: 'Value', clause: 1, option: 'Closed' },
    { do: 'fill', on: 'query', field: 'Value', clause: 2, with: '5' },
    { do: 'tick', on: 'issue', field: 'Private', to: true },
    { do: 'tick row', on: 'issue results', list: 'Issues', row: { Title: 'Login fails' }, to: true },
    { do: 'attach', on: 'issue attachments', field: 'File', file: 'notes.txt' },
    { do: 'press', on: 'issue', button: 'Delete', answer: 'accept' },
    { do: 'press', on: 'project statuses', list: 'Statuses', row: { Status: 'Open' }, button: 'Edit' },
    { do: 'press', on: 'roadmap', list: 'Issues', button: 'Sort by Title' },
    { do: 'press', on: 'user list', button: 'Filter by letter', value: 'A' },
    { do: 'download', on: 'issue results', button: 'Export' },
    { do: 'read', on: 'issue', value: 'Votes' },
    { do: 'read', on: 'issue', field: 'Status' },
    { do: 'read', on: 'issue comments', list: 'Comments' },
    { do: 'read options', on: 'issue', field: 'Status' },
    { do: 'read button', on: 'issue', button: 'Delete' },
    { do: 'read mail', to: 'dev1' },
    { do: 'open mail link', to: 'dev1' },
    { do: 'fetch feed', feed: 'by status', project: 'Website', format: 'RSS' },
    { do: 'call service', operation: 'add category', with: { project: 'Website', name: 'New', parent: '0' } },
];

test('the examples are valid and use every action', () => {
    for (const step of examples) assert.deepEqual(problemsOf(step), [], JSON.stringify(step));
    assert.deepEqual([...new Set(examples.map(step => step.do))].sort(), [...actions].sort());
});

const wrong: [string, object, RegExp][] = [
    ['an unknown action', { do: 'click', on: 'issue' }, /unknown action/],
    ['an unknown screen', { do: 'open', on: 'issues' }, /unknown screen/],
    ['a built-in object key as a screen', { do: 'open', on: 'constructor' }, /unknown screen/],
    ['a built-in object key as a field', { do: 'fill', on: 'issue', field: 'toString', with: 'x' }, /has no field/],
    ['a screen that is part of another', { do: 'open', on: 'issue results' }, /cannot be opened/],
    ['a missing target', { do: 'open', on: 'issue' }, /needs "issue"/],
    ['a target the screen does not use', { do: 'open', on: 'home', project: 'Website' }, /does not use "project"/],
    ['an unknown field', { do: 'fill', on: 'issue', field: 'Titel', with: 'x' }, /has no field/],
    ['a custom field on a screen without them', { do: 'fill', on: 'log in', field: 'custom: Browser', with: 'x' }, /has no field/],
    ['the wrong action for a field', { do: 'fill', on: 'issue', field: 'Status', with: 'x' }, /does not work on/],
    ['a clause field without its clause', { do: 'choose', on: 'query', field: 'Field', option: 'Title' }, /needs "clause"/],
    ['a clause elsewhere', { do: 'fill', on: 'issue', field: 'Title', with: 'x', clause: 1 }, /only for query clauses/],
    ['an unknown button', { do: 'press', on: 'issue', button: 'Close' }, /has no button/],
    ['a row button without its row', { do: 'press', on: 'project statuses', list: 'Statuses', button: 'Edit' }, /needs "row"/],
    ['an unknown column', { do: 'press', on: 'project statuses', list: 'Statuses', row: { Name: 'Open' }, button: 'Edit' }, /has no column/],
    ['a download pressed as a button', { do: 'press', on: 'issue results', button: 'Export' }, /has no button/],
    ['a page button without its page', { do: 'press', on: 'user list', button: 'Go to page' }, /needs "value"/],
    ['a value the button ignores', { do: 'press', on: 'issue', button: 'Save', value: '2' }, /does not use "value"/],
    ['a read of nothing', { do: 'read', on: 'issue' }, /exactly one/],
    ['a read of two things', { do: 'read', on: 'issue', value: 'Votes', field: 'Status' }, /exactly one/],
    ['a CSS selector', { do: 'press', on: 'issue', button: 'Save', selector: '#save' }, /does not use "selector"/],
    ['an unknown feed', { do: 'fetch feed', feed: 'by owner', format: 'RSS' }, /unknown feed/],
    ['an unknown service input', { do: 'call service', operation: 'list statuses', with: { id: '1' } }, /has no input/],
    ['a bad text value', { do: 'fill', on: 'issue', field: 'Title', with: { repeat: 'x', times: 0 } }, /"with" must be/],
];
for (const [name, step, message] of wrong) {
    test(`rejects ${name}`, () => assert.match(problemsOf(step).join('\n'), message));
}

test('a second window needs a second role, and the reverse', () => {
    const step = { do: 'open', on: 'issue', issue: 'Login fails', window: 'second' };
    assert.match(problemsOf(step).join(), /go together/);
    assert.deepEqual(problemsOf(step, { secondRole: 'reporter' } satisfies Partial<Journey>), []);
    assert.match(problemsOf(examples[0], { secondRole: 'reporter' }).join(), /go together/);
});

test('rejects a journey with no steps and an id used twice', () => {
    assert.match(checkJourney(journey([])).join(), /no steps/);
    assert.match(checkAll([journey([examples[0]]), journey([examples[0]])]).join(), /used twice/);
});
