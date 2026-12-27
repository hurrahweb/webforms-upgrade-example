import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import test from 'node:test';
import { fixedOptions } from '../vocabulary/catalog.ts';
import { checkAll } from '../vocabulary/validate.ts';

type Raw = Record<string, any>;
const at = (path: string) => new URL(`../${path}`, import.meta.url);
const seed: Raw = JSON.parse(readFileSync(at('seed/seed.json'), 'utf8'));
const journeys: Raw[] = readdirSync(at('journeys/')).flatMap(name => JSON.parse(readFileSync(at(`journeys/${name}`), 'utf8')));

const projects: Raw[] = seed.projects, users: Raw[] = seed.users;
const display = users.map(user => user['display name'] ?? `${user['first name']} ${user['last name']}`);
const usernames = users.map(user => user.username);
const titles = seed.issues.map((issue: Raw) => issue.title);
const named = (key: string): string[] => projects.flatMap(project => (project[key] ?? []).map((item: Raw | string) => typeof item === 'string' ? item : item.name));
const choices = new Set<string>(['', ...projects.map(project => project.name), ...display, ...Object.keys(seed['default roles']),
    ...['categories', 'statuses', 'priorities', 'issue types', 'resolutions', 'milestones', 'extra roles', 'custom fields', 'queries'].flatMap(named),
    ...projects.flatMap(project => project['custom fields'].flatMap((field: Raw) => field.options ?? []))]);

test('every visible journey is valid and has a recording, and the counts are right', () => {
    assert.deepEqual(checkAll(journeys), []);
    const recording: Raw = JSON.parse(readFileSync(at('recordings/old-app/recording.json'), 'utf8'));
    assert.deepEqual(recording.journeys.map((journey: Raw) => journey.id).sort(), journeys.map(journey => journey.id).sort());
    const counts: Raw = JSON.parse(readFileSync(at('hidden/counts.json'), 'utf8'));
    assert.equal(counts.visible, journeys.length);
    for (const [part, key] of [['roles', (journey: Raw) => journey.role], ['kinds', (journey: Raw) => journey.kind], ['areas', (journey: Raw) => journey.id.split('/')[0]]] as const)
        for (const [name, { total, hidden }] of Object.entries<Raw>(counts[part]))
            assert.equal(journeys.filter(journey => key(journey) === name).length, total - hidden, `${part}: ${name}`);
});

test('the hidden set is encrypted, and its hash is well formed', () => {
    assert.equal(readFileSync(at('hidden/hidden.json.age')).subarray(0, 21).toString(), 'age-encryption.org/v1');
    assert.match(readFileSync(at('hidden/hidden.json.sha256'), 'utf8'), /^[0-9a-f]{64}  hidden\.json\n$/);
});

test('no journey repeats another', () => {
    const seen = new Map<string, string>(), repeats: string[] = [];
    for (const { id, role, secondRole, steps } of journeys) {
        const key = JSON.stringify([role, secondRole, steps]);
        if (seen.has(key)) repeats.push(`${id} repeats ${seen.get(key)}`);
        seen.set(key, id);
    }
    assert.deepEqual(repeats, []);
});

test('every name in a journey is in the seed, or the journey makes it', () => {
    const problems: string[] = [];
    for (const { id, steps } of journeys) {
        const made = new Set<unknown>(steps.map((step: Raw) => step.with));
        const need = (text: unknown, known: Iterable<unknown>, what: string) => { if (![...known].includes(text) && !made.has(text)) problems.push(`${id}: no ${what} "${text}"`); };
        for (const step of steps as Raw[]) {
            for (const [key, known] of [['project', projects.map(project => project.name)], ['issue', titles], ['user', usernames], ['milestone', named('milestones')], ['query', named('queries')]] as const) if (typeof step[key] === 'string') need(step[key], known, key);
            if (step.to !== undefined && typeof step.to === 'string') need(step.to, usernames, 'user');
            if (step.file && !existsSync(at(`seed/files/${step.file}`))) problems.push(`${id}: no file "${step.file}"`);
            if (step.with?.issueId) need(step.with.issueId, titles, 'issue');
            if (step.row?.Title) need(step.row.Title, titles, 'issue');
            if (step.do !== 'choose') continue;
            const fixed = fixedOptions[`${step.on}: ${step.field}`];
            for (const option of [step.option].flat()) need(option, [...fixed ?? choices, ...step.on === 'query' && step.field === 'Field' ? choices : []], `choice for ${step.on}: ${step.field}`);
        }
    }
    assert.deepEqual(problems, []);
});
