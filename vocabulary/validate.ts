import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { buttonsWithValue, feeds, roles, screens, services, type FieldKind, type Screen } from './catalog.ts';

type Raw = Record<string, any>;

// the kinds of field that each action may use
const kindsFor: Record<string, FieldKind[]> = {
    'fill': ['text', 'rich text', 'date'],
    'choose': ['choice', 'many'],
    'tick': ['tick'],
    'attach': ['file'],
    'read options': ['choice', 'many'],
};

const keysFor: Record<string, string[]> = {
    'open': ['on', 'window', 'project', 'issue', 'user', 'milestone', 'query'],
    'fill': ['on', 'window', 'field', 'clause', 'with'],
    'choose': ['on', 'window', 'field', 'clause', 'option'],
    'tick': ['on', 'window', 'field', 'clause', 'to'],
    'tick row': ['on', 'window', 'list', 'row', 'to'],
    'attach': ['on', 'window', 'field', 'file'],
    'press': ['on', 'window', 'button', 'list', 'row', 'answer', 'value'],
    'download': ['on', 'window', 'button', 'list', 'row'],
    'read': ['on', 'window', 'value', 'list', 'field', 'clause'],
    'read options': ['on', 'window', 'field', 'clause'],
    'read button': ['on', 'window', 'button', 'list', 'row'],
    'read mail': ['to'],
    'open mail link': ['to', 'window'],
    'fetch feed': ['feed', 'project', 'query', 'format', 'window'],
    'call service': ['operation', 'with', 'window'],
};
export const actions = Object.keys(keysFor);

const clauseFields = ['Joined by', 'Field', 'Comparison', 'Value'];
const isName = (value: unknown): value is string => typeof value === 'string' && value.trim() !== '';
const isObject = (value: unknown): value is Raw => typeof value === 'object' && value !== null && !Array.isArray(value);
const hasOnly = (value: Raw, ...keys: string[]) => Object.keys(value).sort().join() === [...keys].sort().join();

const isRef = (value: unknown) => isName(value) || isObject(value)
    && (hasOnly(value, 'missing') && value.missing === true || hasOnly(value, 'badId') && typeof value.badId === 'string');

const isText = (value: unknown) => typeof value === 'string' || isObject(value)
    && (hasOnly(value, 'repeat', 'times') && isName(value.repeat) && Number.isInteger(value.times) && value.times > 0
        || hasOnly(value, 'days') && Number.isInteger(value.days) || hasOnly(value, 'issueId') && isName(value.issueId));

// a custom field's name comes from the project, so it is marked and not listed
const isCustomField = (screen: Screen, name: unknown) =>
    screen.customFields === true && typeof name === 'string' && /^custom: \S/.test(name);

function checkStep(step: Raw): string[] {
    const allowed = keysFor[step.do];
    if (!allowed) return [`unknown action "${step.do}"`];

    const problems = Object.keys(step).filter(key => key !== 'do' && !allowed.includes(key)).map(key => `"${step.do}" does not use "${key}"`);
    if (step.window !== undefined && step.window !== 'second') problems.push('"window" can only be "second"');

    if (step.do === 'read mail' || step.do === 'open mail link') {
        if (!isName(step.to)) problems.push('"to" must be a username');
        return problems;
    }
    if (step.do === 'fetch feed') {
        if (!(feeds as readonly string[]).includes(step.feed)) problems.push(`unknown feed "${step.feed}"`);
        if (step.format !== 'RSS' && step.format !== 'Atom') problems.push('"format" must be "RSS" or "Atom"');
        for (const key of ['project', 'query']) if (step[key] !== undefined && !isRef(step[key])) problems.push(`bad reference "${key}"`);
        return problems;
    }
    if (step.do === 'call service') {
        const inputs = Object.hasOwn(services, step.operation) ? services[step.operation] : undefined;
        if (!inputs) return [...problems, `unknown operation "${step.operation}"`];
        if (!isObject(step.with)) return [...problems, '"with" must be an object'];
        for (const [name, value] of Object.entries(step.with)) {
            if (!inputs.includes(name)) problems.push(`"${step.operation}" has no input "${name}"`);
            else if (!isText(value) && !isRef(value)) problems.push(`bad value for "${name}"`);
        }
        return problems;
    }

    const screen = Object.hasOwn(screens, step.on) ? screens[step.on] : undefined;
    if (!screen) return [...problems, `unknown screen "${step.on}"`];

    if (step.do === 'open') {
        if (screen.open === false) return [...problems, `"${step.on}" cannot be opened directly`];
        for (const target of ['project', 'issue', 'user', 'milestone', 'query'] as const) {
            const required = screen.open.includes(target);
            if (step[target] === undefined) { if (required) problems.push(`"${step.on}" needs "${target}"`); }
            else if (!required && !screen.optional?.includes(target)) problems.push(`"${step.on}" does not use "${target}"`);
            else if (!isRef(step[target])) problems.push(`bad reference "${target}"`);
        }
        return problems;
    }

    if (step.do === 'read') {
        const targets = ['value', 'list', 'field'].filter(key => step[key] !== undefined);
        if (targets.length !== 1) return [...problems, '"read" needs exactly one of "value", "list" or "field"'];
        if (step.value !== undefined && !screen.values?.includes(step.value)) problems.push(`"${step.on}" has no value "${step.value}"`);
    }

    let list;
    if (step.list !== undefined) {
        list = screen.lists && Object.hasOwn(screen.lists, step.list) ? screen.lists[step.list] : undefined;
        if (!list) return [...problems, `"${step.on}" has no list "${step.list}"`];
    }
    if (step.row !== undefined) {
        if (!list) problems.push('"row" needs "list"');
        else if (!isObject(step.row) || Object.keys(step.row).length === 0) problems.push('"row" must name at least one column');
        else for (const [column, text] of Object.entries(step.row)) {
            const known = list.columns.includes(column) || list.customColumns && column.startsWith('custom: ');
            if (!known) problems.push(`"${step.list}" has no column "${column}"`);
            if (typeof text !== 'string') problems.push(`the text for column "${column}" must be a string`);
        }
    }

    if (step.do === 'tick row') {
        if (!list?.ticks) problems.push('"tick row" needs a list whose rows can be ticked');
        if (!step.row) problems.push('"tick row" needs "row"');
    }

    if (step.do === 'press' || step.do === 'download' || step.do === 'read button') {
        const buttons = list ? list.buttons ?? [] : step.do === 'download' ? screen.downloads ?? []
            : step.do === 'read button' ? [...screen.buttons ?? [], ...screen.downloads ?? []] : screen.buttons ?? [];
        if (!buttons.includes(step.button)) problems.push(`"${step.list ?? step.on}" has no ${step.do === 'download' ? 'download' : 'button'} "${step.button}"`);
        // sorting acts on the column heading, everything else in a list acts on one row
        const onHeading = String(step.button).startsWith('Sort by ');
        if (list && !step.row && !onHeading) problems.push(`"${step.button}" needs "row"`);
        if (step.do === 'press') {
            if (step.answer !== undefined && step.answer !== 'accept' && step.answer !== 'decline') problems.push('"answer" must be "accept" or "decline"');
            const needsValue = buttonsWithValue.includes(step.button);
            if (needsValue !== isName(step.value)) problems.push(needsValue ? `"${step.button}" needs "value"` : `"${step.button}" does not use "value"`);
        }
    }

    const usesField = step.do in kindsFor || step.do === 'read' && step.field !== undefined;
    if (usesField) {
        const custom = isCustomField(screen, step.field);
        const kind = screen.fields && Object.hasOwn(screen.fields, step.field) ? screen.fields[step.field] : undefined;
        if (!kind && !custom) problems.push(`"${step.on}" has no field "${step.field}"`);
        else if (kind && step.do !== 'read' && !kindsFor[step.do].includes(kind)) {
            // the value of a query clause is typed or chosen, depending on the clause's field
            const clauseValue = step.on === 'query' && step.field === 'Value' && ['choose', 'read options'].includes(step.do);
            if (!clauseValue) problems.push(`"${step.do}" does not work on "${step.field}", a ${kind} field`);
        }
        const needsClause = step.on === 'query' && clauseFields.includes(step.field);
        if (needsClause !== (Number.isInteger(step.clause) && step.clause > 0)) problems.push(needsClause ? `"${step.field}" needs "clause", counted from 1` : '"clause" is only for query clauses');
    }

    if (step.do === 'fill' && !isText(step.with)) problems.push('"with" must be text, a repeat, a day count or an issue id');
    if (step.do === 'choose' && !(typeof step.option === 'string' || Array.isArray(step.option) && step.option.every(isName))) problems.push('"option" must be a name or a list of names');
    if ((step.do === 'tick' || step.do === 'tick row') && typeof step.to !== 'boolean') problems.push('"to" must be true or false');
    if (step.do === 'attach' && !isName(step.file)) problems.push('"file" must name a file in the seed');
    return problems;
}

export function checkJourney(journey: Raw): string[] {
    const problems: string[] = [];
    const known = ['id', 'task', 'role', 'secondRole', 'kind', 'steps'];
    for (const key of Object.keys(journey)) if (!known.includes(key)) problems.push(`unknown key "${key}"`);
    if (!/^[a-z0-9-]+\/[a-z0-9-]+$/.test(journey.id ?? '')) problems.push('"id" must look like area/short-name');
    if (!isName(journey.task)) problems.push('"task" is empty');
    if (!(roles as readonly string[]).includes(journey.role)) problems.push(`unknown role "${journey.role}"`);
    if (journey.secondRole !== undefined && !(roles as readonly string[]).includes(journey.secondRole)) problems.push(`unknown role "${journey.secondRole}"`);
    if (!['normal', 'bad input', 'refused', 'stale'].includes(journey.kind)) problems.push(`unknown kind "${journey.kind}"`);

    const steps: Raw[] = Array.isArray(journey.steps) ? journey.steps : [];
    if (steps.length === 0) problems.push('no steps');
    steps.forEach((step, index) => {
        const found = isObject(step) ? checkStep(step) : ['a step must be an object'];
        problems.push(...found.map(problem => `step ${index + 1}: ${problem}`));
    });
    const usesSecond = steps.some(step => step?.window === 'second');
    if (usesSecond !== (journey.secondRole !== undefined)) problems.push('"secondRole" and the "second" window go together');
    return problems;
}

export function checkAll(journeys: Raw[]): string[] {
    const seen = new Set<string>();
    return journeys.flatMap(journey => {
        const problems = checkJourney(journey);
        if (seen.has(journey.id)) problems.push('the id is used twice');
        seen.add(journey.id);
        return problems.map(problem => `${journey.id}: ${problem}`);
    });
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
    const folder = process.argv[2];
    if (!folder) throw new Error('usage: node vocabulary/validate.ts <folder of journey files>');
    const files = readdirSync(folder, { recursive: true, encoding: 'utf8' }).filter(name => name.endsWith('.json'));
    const journeys = files.flatMap(name => JSON.parse(readFileSync(join(folder, name), 'utf8')) as Raw[]);
    const problems = checkAll(journeys);
    problems.forEach(problem => console.error(problem));
    console.log(`${journeys.length} journeys, ${problems.length} problems`);
    if (problems.length || journeys.length === 0) process.exitCode = 1;
}
