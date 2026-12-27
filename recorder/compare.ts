// node recorder/compare.ts <first folder> <second folder>: every difference between two recordings
import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { compareRecordings, type Recording } from './outcome.ts';

// a recording is one file for each part of the journeys
export function readRecording(folder: string): Recording {
    const parts = readdirSync(folder, { recursive: true, encoding: 'utf8' }).filter(name => name.endsWith('.json')).sort()
        .map((name): Recording => JSON.parse(readFileSync(join(folder, name), 'utf8')));
    if (!parts.length) throw new Error(`no recording in ${folder}`);
    if (new Set(parts.map(part => part.today)).size > 1) throw new Error(`${folder} was recorded on more than one day`);
    return { ...parts[0], journeys: parts.flatMap(part => part.journeys) };
}

if (import.meta.main) {
    const [first, second] = process.argv.slice(2).map(readRecording);
    const differences = compareRecordings(first, second);
    for (const { id, step, what, first, second } of differences)
        console.log(`${id}${step ? ` step ${step}` : ''}: ${what}\n    first:  ${JSON.stringify(first)}\n    second: ${JSON.stringify(second)}`);
    const journeys = new Set(differences.map(difference => difference.id));
    console.log(`${first.journeys.length} journeys, ${first.journeys.length - journeys.size} match, ${journeys.size} differ`);
    process.exitCode = differences.length ? 1 : 0;
}
