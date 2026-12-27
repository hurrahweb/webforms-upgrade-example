// picks whole groups of similar journeys at random, so that no hidden journey has a near-copy among the visible ones
import { randomInt } from 'node:crypto';
import { roles } from '../vocabulary/catalog.ts';
import type { Journey } from '../vocabulary/journey.ts';

export type Random = (below: number) => number;
export const share = 0.3;
export const areaOf = (id: string): string => id.split('/')[0];

const names = ['do', 'on', 'list', 'field', 'button', 'value', 'operation', 'feed'] as const;
const roleEnding = new RegExp(`-(${roles.map(role => role.replaceAll(' ', '-')).join('|')})$`);

// similar journeys have the same steps with another role or other values, or the same name with another role at its end
export function groupsOf(journeys: Journey[]): Journey[][] {
    const groups = new Map<string, Journey[]>();
    for (const journey of journeys) {
        const steps = `steps ${JSON.stringify(journey.steps.map(step => names.map(name => (step as unknown as Record<string, unknown>)[name] ?? null)))}`;
        const keys = [steps, ...roleEnding.test(journey.id) ? [`name ${journey.id.replace(roleEnding, '')}`] : []];
        const joined = [...new Set([[journey], ...keys.flatMap(key => groups.has(key) ? [groups.get(key)!] : [])])].flat();
        for (const key of keys) groups.set(key, joined);
        for (const [key, group] of groups) if (group.some(member => joined.includes(member))) groups.set(key, joined);
    }
    return [...new Set(groups.values())];
}

export function countBy(journeys: Journey[], key: (journey: Journey) => string): Map<string, number> {
    const counts = new Map<string, number>();
    for (const journey of journeys) counts.set(key(journey), (counts.get(key(journey)) ?? 0) + 1);
    return counts;
}

function shuffled<T>(items: T[], random: Random): T[] {
    const result = [...items];
    for (let last = result.length - 1; last > 0; last--) {
        const other = random(last + 1);
        [result[last], result[other]] = [result[other], result[last]];
    }
    return result;
}

// one draw over all groups. A target for each area would always hide the same small groups and never a large one
function drawOnce(groups: Journey[][], total: number, random: Random): Journey[] {
    const drawn: Journey[] = [];
    for (const group of shuffled(groups, random)) {
        if (drawn.length >= total * share) break;
        drawn.push(...group);
    }
    return drawn;
}

// at least 30% in all and at most 2 points more, some of every area, and 25% to 35% of every role and kind
function balanced(all: Journey[], drawn: Journey[]): boolean {
    const part = drawn.length / all.length;
    if (part < share || part > share + 0.02) return false;
    if (countBy(drawn, journey => areaOf(journey.id)).size !== countBy(all, journey => areaOf(journey.id)).size) return false;
    return [(journey: Journey) => journey.role, (journey: Journey) => journey.kind].every(key => {
        const hidden = countBy(drawn, key);
        // a small kind cannot come near 30%, so one journey more or less is allowed
        return [...countBy(all, key)].every(([name, total]) => Math.abs((hidden.get(name) ?? 0) - total * share) <= Math.max(1, total * 0.05));
    });
}

export function draw(journeys: Journey[], random: Random = below => randomInt(below)): Set<string> {
    const groups = groupsOf(journeys);
    for (let attempt = 0; attempt < 100_000; attempt++) {
        const drawn = drawOnce(groups, journeys.length, random);
        if (balanced(journeys, drawn)) return new Set(drawn.map(journey => journey.id));
    }
    throw new Error('no balanced draw found');
}
