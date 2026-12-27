import assert from 'node:assert/strict';
import test from 'node:test';
import { checkSeed, compareFacts, expectedFacts, loadSeed } from '../seed/seed.ts';
import { facts, permissions } from '../vocabulary/catalog.ts';

const today = new Date(Date.UTC(2026, 0, 31));

test('the seed has no problems', () => assert.deepEqual(checkSeed(loadSeed()), []));

test('the seed has an example of every fact except the ones that a journey must make', () => {
    const seen = new Set(expectedFacts(loadSeed()).map(fact => fact.fact));
    assert.deepEqual(Object.keys(facts).filter(fact => !seen.has(fact)), ['password changed', 'setting', 'log cleared']);
});

test('the check finds a bad name, a broken history and a user who cannot sign in', () => {
    const seed = loadSeed();
    seed.issues[0].status = 'Paused';
    seed.issues[1].history![0].new = 'Low';
    seed.signInAs.reporter = ['lena.ford'];
    const problems = checkSeed(seed).join('\n');
    assert.match(problems, /unknown status "Paused"/);
    assert.match(problems, /history ends with Priority "Low"/);
    assert.match(problems, /"lena.ford" cannot sign in/);
});

test('a comparison reports a changed fact and a duplicate', () => {
    const expected = expectedFacts(loadSeed());
    const actual = structuredClone(expected);
    actual[0]['display name'] = 'Someone Else';
    actual.push(structuredClone(expected[5]));
    const { missing, extra } = compareFacts(expected, actual);
    assert.equal(missing.length, 1);
    assert.equal(extra.length, 2);
});
