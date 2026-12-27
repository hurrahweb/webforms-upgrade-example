import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { facts, permissions, roles, type Role } from '../vocabulary/catalog.ts';

export interface Day { days: number }
interface At extends Day { time: string }
interface Named { name: string }
export type Value = string | number | boolean | null | Day | Value[] | { [key: string]: Value };

export interface User {
    'username': string; 'first name': string; 'last name': string; 'super user'?: boolean; 'authorized'?: boolean; 'locked out'?: boolean;
    'wants email'?: boolean; 'issue page size'?: number;
}
export interface CustomField extends Named { type: string; 'data type': string; required?: boolean; options?: string[] }
export interface Clause { join: string; field?: string; 'custom field'?: string; compare: string; value: string }
export interface Query extends Named { owner: string; public?: boolean; clauses: Clause[] }
export interface ExtraRole extends Named { description: string; 'auto assigned'?: boolean; permissions: string[] }
export interface Milestone extends Named { due?: Day; released?: Day; completed?: boolean; notes?: string }
export interface Project extends Named {
    code: string; description: string; manager: string; 'access type': 'Public' | 'Private'; 'allows attachments': boolean;
    'attachment storage': 'None' | 'File system' | 'Database'; 'allows voting': boolean; members: Record<string, string[]>; 'extra roles'?: ExtraRole[];
    categories: (Named & { parent?: string; disabled?: boolean })[]; statuses: (Named & { closed?: boolean })[];
    priorities: string[]; 'issue types': string[]; resolutions: string[]; milestones: Milestone[]; 'custom fields': CustomField[];
    defaults?: { values: Record<string, string>; 'hidden on new': string[]; 'hidden on existing': string[] };
    'notified users': string[]; queries: Query[];
}
export interface Issue {
    project: string; title: string; description: string; created: At; creator: string; owner?: string; assigned?: string;
    type?: string; status?: string; priority?: string; category?: string; milestone?: string; 'affected milestone'?: string; resolution?: string;
    due?: Day; private?: boolean; estimation?: number; progress?: number; deleted?: boolean; votes?: string[];
    'custom fields'?: Record<string, string | boolean | Day>;
    history?: (At & { user: string; item: string; old: string; new: string })[];
    comments?: (At & { author: string; text: string })[];
    attachments?: (At & { creator: string; file: string; 'content type': string; description: string })[];
    'time entries'?: (At & { user: string; hours: number; comment?: string })[];
    subscribers?: string[];
    revisions?: { revision: number; repository: string; author: string; date: Day; message: string; changeset: string; branch: string }[];
}
export interface Seed {
    password: string;
    signInAs: Record<Exclude<Role, 'visitor'>, string[]>;
    'default roles': Record<string, string[]>;
    users: User[]; projects: Project[]; issues: Issue[];
    'issue links': { kind: 'parent' | 'related'; from: string; to: string }[];
}

export type Fact = { fact: string } & Record<string, Value>;

export const defaultFields = ['Status', 'Owned by', 'Priority', 'Affected milestone', 'Assigned to', 'Private', 'Category', 'Due date', 'Type',
    'Percent complete', 'Milestone', 'Estimation', 'Resolution'];

export const loadSeed = (): Seed => JSON.parse(readFileSync(new URL('./seed.json', import.meta.url), 'utf8'));
export const seedFile = (name: string): Buffer => readFileSync(new URL(`./files/${name}`, import.meta.url));
export const sha256 = (content: Buffer): string => createHash('sha256').update(content).digest('hex');
export const email = (username: string): string => `${username}@example.com`;
export const displayName = (user: User): string => `${user['first name']} ${user['last name']}`;

// a saved comment, attachment or time entry also leaves a history row
export function fullHistory(issue: Issue): NonNullable<Issue['history']> {
    const row = (at: At, user: string, item: string, old: string, value: string) => ({ days: at.days, time: at.time, user, item, old, new: value });
    return [
        ...issue.history ?? [],
        ...(issue.comments ?? []).map(comment => row(comment, comment.author, 'Comment', '', 'Added')),
        ...(issue.attachments ?? []).map(file => row(file, file.creator, 'Attachment', file.file, 'Added')),
        ...(issue['time entries'] ?? []).map(entry => row(entry, entry.user, 'Time Logged', '', String(entry.hours))),
    ].sort((a, b) => a.days - b.days || a.time.localeCompare(b.time));
}

const sorted = (values: string[]): string[] => [...values].sort();

// every fact that an app must report after it loads the seed, in the words of the catalog
export function expectedFacts(seed: Seed): Fact[] {
    const result: Fact[] = [];
    const add = (fact: string, fields: Record<string, Value>) => { result.push({ fact, ...fields }); };

    for (const user of seed.users) {
        add('user', {
            'username': user.username, 'first name': user['first name'], 'last name': user['last name'], 'display name': displayName(user),
            'email': email(user.username), 'authorized': user.authorized ?? true, 'locked out': user['locked out'] ?? false,
            'super user': user['super user'] ?? false, 'wants email': user['wants email'] ?? true, 'issue page size': user['issue page size'] ?? 10,
        });
    }

    for (const project of seed.projects) {
        const of = { project: project.name };
        add('project', {
            'name': project.name, 'code': project.code, 'description': project.description, 'manager': project.manager,
            'access type': project['access type'], 'disabled': false, 'allows attachments': project['allows attachments'],
            'attachment storage': project['attachment storage'], 'allows voting': project['allows voting'], 'has image': false,
        });
        for (const [user, names] of Object.entries(project.members)) add('member', { ...of, user, roles: sorted(names) });
        for (const [name, granted] of Object.entries(seed['default roles']))
            add('role', { ...of, name, description: name, 'auto assigned': false, permissions: sorted(granted) });
        for (const role of project['extra roles'] ?? [])
            add('role', { ...of, name: role.name, description: role.description, 'auto assigned': role['auto assigned'] ?? false, permissions: sorted(role.permissions) });
        for (const category of project.categories) add('category', { ...of, name: category.name, parent: category.parent ?? null, disabled: category.disabled ?? false });
        project.statuses.forEach((status, i) => add('status', { ...of, name: status.name, order: i + 1, closed: status.closed ?? false }));
        project.priorities.forEach((name, i) => add('priority', { ...of, name, order: i + 1 }));
        project['issue types'].forEach((name, i) => add('issue type', { ...of, name, order: i + 1 }));
        project.resolutions.forEach((name, i) => add('resolution', { ...of, name, order: i + 1 }));
        project.milestones.forEach((milestone, i) => add('milestone', {
            ...of, name: milestone.name, order: i + 1, due: milestone.due ?? null, released: milestone.released ?? null,
            completed: milestone.completed ?? false, notes: milestone.notes ?? '',
        }));
        for (const field of project['custom fields'])
            add('custom field', { ...of, name: field.name, type: field.type, 'data type': field['data type'], required: field.required ?? false, options: field.options ?? [] });
        if (project.defaults) {
            for (const field of defaultFields) {
                add('project default', {
                    ...of, field, value: project.defaults.values[field] ?? null,
                    'shown on new': !project.defaults['hidden on new'].includes(field), 'shown on existing': !project.defaults['hidden on existing'].includes(field),
                });
            }
        }
        for (const user of project['notified users']) add('project notification', { ...of, user });
        for (const query of project.queries) {
            add('query', {
                ...of, owner: query.owner, name: query.name, public: query.public ?? false,
                clauses: query.clauses.map(clause => ({ join: clause.join, field: clause.field ?? clause['custom field']!, compare: clause.compare, value: clause.value })),
            });
        }
    }

    for (const issue of seed.issues) {
        const project = seed.projects.find(p => p.name === issue.project)!;
        const of = { issue: issue.title };
        add('issue', {
            'project': issue.project, 'title': issue.title, 'description': issue.description, 'status': issue.status ?? null,
            'closed': project.statuses.find(status => status.name === issue.status)?.closed ?? false, 'priority': issue.priority ?? null,
            'type': issue.type ?? null, 'category': issue.category ?? null, 'milestone': issue.milestone ?? null,
            'affected milestone': issue['affected milestone'] ?? null, 'resolution': issue.resolution ?? null, 'creator': issue.creator,
            'owner': issue.owner ?? null, 'assigned': issue.assigned ?? null, 'due': issue.due ?? null, 'private': issue.private ?? false,
            'estimation': issue.estimation ?? 0, 'progress': issue.progress ?? 0, 'deleted': issue.deleted ?? false,
            'votes': sorted(issue.votes ?? []), 'custom fields': issue['custom fields'] ?? {},
        });
        for (const comment of issue.comments ?? []) add('comment', { ...of, author: comment.author, text: comment.text });
        for (const entry of issue['time entries'] ?? []) {
            if (entry.comment) add('comment', { ...of, author: entry.user, text: entry.comment });
            add('time entry', { ...of, user: entry.user, date: { days: entry.days }, hours: entry.hours, comment: entry.comment ?? '' });
        }
        for (const file of issue.attachments ?? []) {
            const content = seedFile(file.file);
            add('attachment', {
                ...of, name: file.file, description: file.description, size: content.length, 'content type': file['content type'],
                'content hash': sha256(content), creator: file.creator,
            });
        }
        for (const row of fullHistory(issue)) add('history', { ...of, user: row.user, item: row.item, old: row.old, new: row.new });
        for (const user of issue.subscribers ?? []) add('subscription', { ...of, user });
        for (const revision of issue.revisions ?? []) add('revision', { ...of, ...revision });
    }
    for (const link of seed['issue links']) add('issue link', { ...link });
    return result;
}

// key order must not matter in a comparison
export function canonical(value: Value): string {
    if (Array.isArray(value)) return `[${value.map(canonical).join(',')}]`;
    if (value === null || typeof value !== 'object') return JSON.stringify(value);
    return `{${Object.keys(value).sort().map(key => `${JSON.stringify(key)}:${canonical((value as Record<string, Value>)[key])}`).join(',')}}`;
}

export function compareFacts(expected: Fact[], actual: Fact[]): { missing: string[]; extra: string[] } {
    const left = actual.map(canonical);
    const missing: string[] = [];
    for (const fact of expected.map(canonical)) {
        const at = left.indexOf(fact);
        if (at < 0) missing.push(fact); else left.splice(at, 1);
    }
    return { missing, extra: left };
}

// finds names that point at nothing, and history that does not end at the saved value
export function checkSeed(seed: Seed): string[] {
    const problems: string[] = [];
    const users = new Map(seed.users.map(user => [user.username, user]));
    const known = (where: string, what: string, name: string | undefined, names: Iterable<string>) => {
        if (name !== undefined && ![...names].includes(name)) problems.push(`${where}: unknown ${what} "${name}"`);
    };
    const unique = (what: string, names: string[]) => {
        for (const name of new Set(names.filter((n, i) => names.indexOf(n) !== i))) problems.push(`${what} "${name}" is used twice`);
    };
    unique('user', [...users.keys()].length === seed.users.length ? [] : seed.users.map(user => user.username));
    unique('issue', seed.issues.map(issue => issue.title));

    for (const role of roles) {
        if (role === 'visitor') continue;
        if (!seed.signInAs[role]?.length) problems.push(`no user signs in as "${role}"`);
        for (const name of seed.signInAs[role] ?? []) {
            known(role, 'user', name, users.keys());
            if (users.get(name)?.authorized === false || users.get(name)?.['locked out']) problems.push(`${role}: "${name}" cannot sign in`);
        }
    }

    for (const project of seed.projects) {
        const where = project.name;
        const roleNames = [...Object.keys(seed['default roles']), ...(project['extra roles'] ?? []).map(role => role.name)];
        for (const granted of [...Object.values(seed['default roles']), ...(project['extra roles'] ?? []).map(role => role.permissions)])
            for (const name of granted) known(where, 'permission', name, permissions);
        known(where, 'manager', project.manager, users.keys());
        for (const [user, names] of Object.entries(project.members)) {
            known(where, 'member', user, users.keys());
            for (const name of names) known(where, 'role', name, roleNames);
        }
        for (const user of project['notified users']) known(where, 'notified user', user, Object.keys(project.members));
        project.categories.forEach((category, i) => known(where, 'parent category', category.parent, project.categories.slice(0, i).map(c => c.name)));
        for (const field of [...Object.keys(project.defaults?.values ?? {}), ...project.defaults?.['hidden on new'] ?? [], ...project.defaults?.['hidden on existing'] ?? []])
            known(where, 'default field', field, defaultFields);
        for (const query of project.queries) known(where, 'query owner', query.owner, Object.keys(project.members));
    }

    for (const issue of seed.issues) {
        const project = seed.projects.find(p => p.name === issue.project);
        const where = issue.title;
        if (!project) { problems.push(`${where}: unknown project "${issue.project}"`); continue; }
        const names = (list: Named[]) => list.map(item => item.name);
        known(where, 'status', issue.status, names(project.statuses));
        known(where, 'priority', issue.priority, project.priorities);
        known(where, 'type', issue.type, project['issue types']);
        known(where, 'category', issue.category, names(project.categories));
        known(where, 'milestone', issue.milestone, names(project.milestones));
        known(where, 'affected milestone', issue['affected milestone'], names(project.milestones));
        known(where, 'resolution', issue.resolution, project.resolutions);
        for (const field of Object.keys(issue['custom fields'] ?? {})) known(where, 'custom field', field, names(project['custom fields']));
        const people = [issue.creator, issue.owner, issue.assigned, ...issue.votes ?? [], ...issue.subscribers ?? [], ...fullHistory(issue).map(row => row.user)];
        for (const user of people) known(where, 'member', user, Object.keys(project.members));
        if (issue.attachments?.length && !project['allows attachments']) problems.push(`${where}: the project does not allow attachments`);

        const display = (username?: string) => username ? displayName(users.get(username)!) : undefined;
        const now: Record<string, string | undefined> = {
            'Status': issue.status, 'Priority': issue.priority, 'Resolution': issue.resolution, 'Milestone': issue.milestone, 'Category': issue.category,
            'Assigned to': display(issue.assigned), 'Owner': display(issue.owner), 'Progress': `${issue.progress ?? 0} %`,
        };
        const last: Record<string, string> = {};
        for (const row of issue.history ?? []) {
            if (row.days < issue.created.days) problems.push(`${where}: history before the issue exists`);
            if (last[row.item] !== undefined && last[row.item] !== row.old) problems.push(`${where}: ${row.item} jumps from "${last[row.item]}" to "${row.old}"`);
            last[row.item] = row.new;
        }
        for (const [item, value] of Object.entries(last)) if (now[item] !== value) problems.push(`${where}: history ends with ${item} "${value}", the issue has "${now[item]}"`);
    }
    for (const link of seed['issue links']) for (const title of [link.from, link.to]) known('issue link', 'issue', title, seed.issues.map(issue => issue.title));

    for (const { fact, ...fields } of expectedFacts(seed))
        for (const field of Object.keys(fields)) known(fact, 'fact field', field, facts[fact] ?? []);
    return problems;
}
