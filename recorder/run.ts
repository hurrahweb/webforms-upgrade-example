import type { Journey, Step } from '../vocabulary/journey.ts';
import type { Fact, Value } from '../seed/seed.ts';
import { factChanges, type JourneyResult, type StepResult } from './outcome.ts';
import { normalize, type Names } from './normalize.ts';

// thrown by an adapter when the page does not offer what the step names
export class Absent extends Error {}

export interface Seen { screen: string; refused?: boolean; messages: string[]; question?: string; scriptRan: boolean }

// one person's browser. The other app has its own
export interface Person {
    // does the step and returns what it recorded
    act(step: Step): Promise<Value | undefined>;
    // what the person sees after the step
    look(): Promise<Seen>;
    // true when a request that can save something was sent since the last call
    mayHaveSaved(): boolean;
}

export interface App {
    name: string;
    // the starting data, no mail, and one browser for each person, signed in
    start(journey: Journey): Promise<{ first: Person; second?: Person }>;
    finish(facts: { before: Fact[]; after: Fact[] }): Promise<void>;
    facts(): Promise<Fact[]>;
    names(): Promise<Names>;
}

// these only look, so a journey continues after one that finds nothing
const looks = new Set(['read', 'read options', 'read button', 'read mail']);

export async function runJourney(app: App, journey: Journey): Promise<JourneyResult> {
    const result: JourneyResult = { id: journey.id, steps: [] };
    const { first, second } = await app.start(journey);
    const start = await app.facts();
    let before = start;
    try {
        for (const [index, step] of journey.steps.entries()) {
            const person = 'window' in step && step.window ? second! : first;
            const outcome: StepResult = { screen: '' };
            let recorded: Value | undefined;
            try {
                recorded = await person.act(step);
            } catch (error) {
                if (!(error instanceof Absent)) throw error;
                outcome.absent = error.message;
            }
            const seen = await person.look();
            outcome.screen = seen.screen;
            if (seen.refused) outcome.refused = true;
            if (seen.scriptRan) outcome.scriptRan = true;
            const last = index === journey.steps.length - 1;
            const saved = person.mayHaveSaved() || last;
            if (saved) {
                const after = await app.facts();
                const names = await app.names();
                const changes = factChanges(before, after);
                if (changes) outcome.facts = normalize(changes as unknown as Value, names) as unknown as StepResult['facts'];
                before = after;
            }
            const names = await app.names();
            if (seen.messages.length) outcome.messages = normalize(seen.messages, names) as string[];
            if (seen.question) outcome.question = normalize(seen.question, names) as string;
            if (recorded !== undefined) outcome.result = normalize(recorded, names);
            result.steps.push(outcome);
            if (outcome.absent && !looks.has(step.do)) {
                if (!last) result.stoppedAt = index + 1;
                break;
            }
        }
    } catch (error) {
        // the recorder itself failed. This is never an outcome of the app
        result.failure = `step ${result.steps.length + 1}: ${(error as Error).message.split('\n').slice(0, 6).join('\n')}`;
    } finally {
        await app.finish({ before: start, after: before });
    }
    return result;
}
