import type { Fact, Value } from '../seed/seed.ts';
import { canonical } from '../seed/seed.ts';

// a fact of the same record with other content. The names of the record stay outside "from" and "to"
export interface Change { [name: string]: Value; from: Record<string, Value>; to: Record<string, Value> }
export interface FactChanges { added?: Fact[]; removed?: Fact[]; changed?: Change[] }

export interface StepResult {
    screen: string;
    // the app sent the user to the sign-in screen or to "access denied"
    refused?: true;
    messages?: string[];
    // the question that a press had to answer
    question?: string;
    facts?: FactChanges;
    scriptRan?: true;
    // what a read, download, feed, mail or service step recorded
    result?: Value;
    // the step names a part that the page does not show, or shows but does not let the user change
    absent?: string;
}

export interface JourneyResult { id: string; steps: StepResult[]; stoppedAt?: number; failure?: string }
export interface Recording { app: string; today: string; journeys: JourneyResult[] }

// the fields that name a record. A fact without an entry is only added or removed
const namedBy: Record<string, string[]> = {
    'user': ['username'], 'project': ['name'], 'member': ['project', 'user'], 'role': ['project', 'name'], 'category': ['project', 'name'],
    'status': ['project', 'name'], 'priority': ['project', 'name'], 'milestone': ['project', 'name'], 'issue type': ['project', 'name'],
    'resolution': ['project', 'name'], 'custom field': ['project', 'name'], 'project default': ['project', 'field'],
    'issue': ['project', 'title'], 'query': ['project', 'owner', 'name'], 'setting': ['name'],
};

const sorted = <T extends Value>(items: T[]): T[] => [...items].sort((a, b) => canonical(a) < canonical(b) ? -1 : 1);

export function factChanges(before: Fact[], after: Fact[]): FactChanges | undefined {
    const count = (facts: Fact[]) => {
        const counts = new Map<string, { fact: Fact; times: number }>();
        for (const fact of facts) {
            const key = canonical(fact);
            const entry = counts.get(key);
            if (entry) entry.times++;
            else counts.set(key, { fact, times: 1 });
        }
        return counts;
    };
    const [old, now] = [count(before), count(after)];
    const extra = (from: typeof old, other: typeof old): Fact[] => [...from].flatMap(([key, { fact, times }]) =>
        Array.from({ length: Math.max(0, times - (other.get(key)?.times ?? 0)) }, () => fact));
    let removed = extra(old, now);
    let added = extra(now, old);

    const nameOf = (fact: Fact): string | undefined => namedBy[fact.fact] && canonical([fact.fact, ...namedBy[fact.fact].map(name => fact[name])]);
    const changed: Change[] = [];
    for (const fact of [...removed]) {
        const name = nameOf(fact);
        if (!name) continue;
        const same = (facts: Fact[]) => facts.filter(other => nameOf(other) === name);
        // two records with one name cannot be paired, so they stay added and removed
        if (same(removed).length !== 1 || same(added).length !== 1) continue;
        const next = same(added)[0];
        const fields = Object.keys({ ...fact, ...next }).filter(field => canonical(fact[field] ?? null) !== canonical(next[field] ?? null));
        const pick = (source: Fact) => Object.fromEntries(fields.map(field => [field, source[field] ?? null]));
        changed.push({ fact: fact.fact, ...Object.fromEntries(namedBy[fact.fact].map(key => [key, fact[key]])), from: pick(fact), to: pick(next) });
        removed = removed.filter(other => other !== fact);
        added = added.filter(other => other !== next);
    }
    if (!added.length && !removed.length && !changed.length) return undefined;
    return {
        ...added.length && { added: sorted(added) }, ...removed.length && { removed: sorted(removed) }, ...changed.length && { changed: sorted(changed) },
    };
}

// the app lists history rows of one moment in any order, and a recording keeps only their day
function settled(result: Value): Value {
    if (!Array.isArray(result)) return result;
    const dayOf = (row: Value): Value | undefined => row && typeof row === 'object' && !Array.isArray(row) ? (row as Record<string, Value>)['Date modified'] : undefined;
    const groups: Value[][] = [];
    for (const row of result) {
        const group = groups.at(-1);
        if (group && dayOf(row) !== undefined && dayOf(row) === dayOf(group[0])) group.push(row);
        else groups.push([row]);
    }
    return groups.flatMap(sorted);
}

export interface Difference { id: string; step?: number; what: string; first: Value; second: Value }

// every part of a step result, so that a difference names its part
const parts: (keyof StepResult)[] = ['screen', 'refused', 'messages', 'question', 'facts', 'scriptRan', 'result', 'absent'];

export function compareRecordings(first: Recording, second: Recording): Difference[] {
    const differences: Difference[] = [];
    const others = new Map(second.journeys.map(journey => [journey.id, journey]));
    for (const journey of first.journeys) {
        const { id } = journey;
        const other = others.get(id);
        others.delete(id);
        if (!other) { differences.push({ id, what: 'journey', first: 'recorded', second: 'not recorded' }); continue; }
        if (journey.failure || other.failure) differences.push({ id, what: 'failure', first: journey.failure ?? null, second: other.failure ?? null });
        if (journey.steps.length !== other.steps.length) differences.push({ id, what: 'steps run', first: journey.steps.length, second: other.steps.length });
        journey.steps.slice(0, other.steps.length).forEach((step, index) => {
            for (const part of parts) {
                const [a, b] = [step[part] ?? null, other.steps[index][part] ?? null] as Value[];
                if (canonical(settled(a)) !== canonical(settled(b))) differences.push({ id, step: index + 1, what: part, first: a, second: b });
            }
        });
    }
    for (const id of others.keys()) differences.push({ id, what: 'journey', first: 'not recorded', second: 'recorded' });
    return differences;
}
