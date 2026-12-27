// node split/split.ts <new folder>: the visible journeys, the encrypted hidden ones, the hash and the counts. It never prints a hidden name
import { execFileSync } from 'node:child_process';
import { createHash, randomBytes } from 'node:crypto';
import { mkdirSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { readRecording } from '../recorder/compare.ts';
import type { Recording } from '../recorder/outcome.ts';
import type { Journey } from '../vocabulary/journey.ts';
import { areaOf, countBy, draw, groupsOf } from './draw.ts';

const root = join(import.meta.dirname, '..');
const written = (value: unknown): string => `${JSON.stringify(value, null, 4)}\n`;

export function split(folder: string, keyFile = join(root, 'split/public-key.txt')): { hidden: Set<string>; hash: string } {
    const files = readdirSync(join(root, 'journeys')).filter(name => name.endsWith('.json')).sort()
        .map(name => ({ name, journeys: JSON.parse(readFileSync(join(root, 'journeys', name), 'utf8')) as Journey[] }));
    const all = files.flatMap(file => file.journeys);
    const recording = readRecording(join(root, 'recordings/first'));
    const recorded = new Set(recording.journeys.map(journey => journey.id));
    if (recorded.size !== all.length || all.some(journey => !recorded.has(journey.id))) throw new Error('the recording does not hold the same journeys');

    const hidden = draw(all);
    const part = (keep: boolean): Recording => ({
        ...recording, journeys: recording.journeys.filter(journey => hidden.has(journey.id) === keep).sort((a, b) => a.id < b.id ? -1 : 1),
    });
    // without the random salt, a guess of the hidden set could be tested against the published hash
    const secret = written({ salt: randomBytes(32).toString('hex'), journeys: all.filter(journey => hidden.has(journey.id)), recording: part(true) });
    const hash = createHash('sha256').update(secret).digest('hex');

    // a second draw over the first would let somebody choose the easier one, so an existing folder is an error
    mkdirSync(folder);
    mkdirSync(join(folder, 'journeys'));
    for (const { name, journeys } of files) {
        const visible = journeys.filter(journey => !hidden.has(journey.id));
        if (visible.length) writeFileSync(join(folder, 'journeys', name), written(visible));
    }
    writeFileSync(join(folder, 'recording.json'), written(part(false)));
    writeFileSync(join(folder, 'hidden.json.age'), execFileSync('age', ['-R', keyFile], { input: secret, maxBuffer: 1 << 28 }));
    writeFileSync(join(folder, 'hidden.json.sha256'), `${hash}  hidden.json\n`);

    const drawn = all.filter(journey => hidden.has(journey.id));
    const table = (key: (journey: Journey) => string) => Object.fromEntries([...countBy(all, key)].sort()
        .map(([name, total]) => [name, { total, hidden: countBy(drawn, key).get(name) ?? 0 }]));
    writeFileSync(join(folder, 'counts.json'), written({
        total: all.length, hidden: hidden.size, visible: all.length - hidden.size,
        groups: { total: groupsOf(all).length, hidden: groupsOf(drawn).length },
        roles: table(journey => journey.role), kinds: table(journey => journey.kind), areas: table(journey => areaOf(journey.id)),
    }));
    return { hidden, hash };
}

if (import.meta.main) {
    const folder = process.argv[2];
    if (!folder) throw new Error('name the new folder');
    const { hidden, hash } = split(folder);
    console.log(`${hidden.size} hidden journeys, sha256 ${hash}`);
}
