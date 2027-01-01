// writes the starting data as rows for an old BugNET database: node seed/old-database.ts <folder>
import { createHmac } from 'node:crypto';
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { permissions } from '../vocabulary/catalog.ts';
import { displayName, email, expectedFacts, fullHistory, loadSeed, seedFile, type Day, type Seed } from './seed.ts';

type Cell = string | number | boolean | null | Buffer | { raw: string };

// the numbers of the old permission table, in the words of the catalog
const permissionIds: Record<string, number> = {
    'Close issues': 1, 'Add issues': 2, 'Assign issues': 3, 'Edit issues': 4, 'Subscribe issues': 5, 'Delete issues': 6, 'Add comments': 7,
    'Edit comments': 8, 'Delete comments': 9, 'Add attachments': 10, 'Delete attachments': 11, 'Add related issues': 12,
    'Delete related issues': 13, 'Re-open issues': 14, 'Edit own comments': 15, 'Edit issue descriptions': 16, 'Edit issue titles': 17,
    'Edit project': 18, 'Add time entries': 19, 'Delete time entries': 20, 'Create project': 21, 'Add queries': 22, 'Delete queries': 23,
    'Clone project': 24, 'Add sub issues': 25, 'Delete sub issues': 26, 'Add parent issues': 27, 'Delete parent issues': 28,
    'Delete project': 29, 'Change issue status': 31, 'Edit queries': 32,
};
const fieldTypes = ['', 'Text', 'Drop Down List', 'Date', 'Rich Text', 'Yes / No', 'User List'];
const dataTypes = ['String', 'Integer', 'Double', 'Date', 'Currency'];
const storages = ['None', 'File system', 'Database'];
const comparisons: Record<string, string> = {
    'EQUALS': '=', 'NOT EQUALS': '<>', 'LIKE': 'LIKE', 'GREATER THAN': '>', 'GREATER THAN EQUALS': '>=', 'LESS THAN': '<', 'LESS THAN EQUALS': '<=',
};
const visibility: Record<string, string> = {
    'Status': 'Status', 'Owned by': 'OwnedBy', 'Priority': 'Priority', 'Affected milestone': 'AffectedMilestone', 'Assigned to': 'AssignedTo',
    'Private': 'Private', 'Category': 'Category', 'Due date': 'DueDate', 'Type': 'Type', 'Percent complete': 'PercentComplete',
    'Milestone': 'Milestone', 'Estimation': 'Estimation', 'Resolution': 'Resolution',
};
const sqlTypes = { int: 8, text: 12, user: 14 };

export function oldDatabaseSql(seed: Seed, today: Date): string {
    const batches: string[] = [];
    const day = ({ days }: Day): string => new Date(today.getTime() + days * 86_400_000).toISOString().slice(0, 10);
    const literal = (cell: Cell): string => cell === null ? 'NULL' : Buffer.isBuffer(cell) ? `0x${cell.toString('hex')}`
        : typeof cell === 'object' ? cell.raw : typeof cell === 'boolean' ? (cell ? '1' : '0') : typeof cell === 'number' ? String(cell)
        : `N'${cell.replaceAll("'", "''")}'`;
    const insert = (table: string, row: Record<string, Cell>) => {
        batches.push(`INSERT dbo.${table} ([${Object.keys(row).join('], [')}]) VALUES (${Object.values(row).map(literal).join(', ')});`);
    };
    // rows get the numbers that an identity column gives to an empty table
    const counters = new Map<string, number>();
    const add = (table: string, row: Record<string, Cell>): number => {
        insert(table, row);
        counters.set(table, (counters.get(table) ?? 0) + 1);
        return counters.get(table)!;
    };

    const userId = (name: string): string => {
        const index = seed.users.findIndex(user => user.username === name);
        if (index < 0) throw new Error(`unknown user "${name}"`);
        return `00000000-0000-4000-8000-${String(index + 1).padStart(12, '0')}`;
    };
    const user = (name: string | undefined): Cell => name === undefined ? null : userId(name);

    const site = '00000000-0000-4000-9000-000000000001';
    insert('Applications', { ApplicationName: 'BugNET', ApplicationId: site });
    for (const person of seed.users) {
        const id = userId(person.username);
        const salt = Buffer.from(id.replaceAll('-', ''), 'hex');
        const key = Buffer.alloc(64, salt);
        insert('Users', { ApplicationId: site, UserId: id, UserName: person.username, IsAnonymous: false, LastActivityDate: day({ days: -1 }) });
        insert('Memberships', {
            ApplicationId: site, UserId: id, Password: createHmac('sha256', key).update(seed.password, 'utf16le').digest('base64'), PasswordFormat: 1,
            PasswordSalt: salt.toString('base64'), Email: email(person.username), IsApproved: person.authorized ?? true, IsLockedOut: person['locked out'] ?? false,
            CreateDate: day({ days: -90 }), LastLoginDate: day({ days: -1 }), LastPasswordChangedDate: day({ days: -90 }), LastLockoutDate: '1754-01-01',
            FailedPasswordAttemptCount: 0, FailedPasswordAttemptWindowStart: '1754-01-01', FailedPasswordAnswerAttemptCount: 0,
            FailedPasswordAnswerAttemptWindowsStart: '1754-01-01',
        });
        insert('BugNet_UserProfiles', {
            UserName: person.username, FirstName: person['first name'], LastName: person['last name'], DisplayName: displayName(person),
            IssuesPageSize: person['issue page size'] ?? 10, PreferredLocale: 'en-US', LastUpdate: day({ days: -90 }), SelectedIssueColumns: '',
            ReceiveEmailNotifications: person['wants email'] ?? true,
        });
        // the installer's script already made role 1, Super Users
        if (person['super user']) insert('BugNet_UserRoles', { UserId: id, RoleId: 1 });
    }
    counters.set('BugNet_Roles', 1);

    const superUser = userId(seed.signInAs['super user'][0]);
    const lists = new Map<string, Record<string, Map<string, number>>>();
    for (const project of seed.projects) {
        const ProjectId = add('BugNet_Projects', {
            ProjectName: project.name, ProjectCode: project.code, ProjectDescription: project.description, AttachmentUploadPath: `\\${project.code}`,
            DateCreated: day({ days: -90 }), ProjectDisabled: false, ProjectAccessType: project['access type'] === 'Public' ? 1 : 2,
            ProjectManagerUserId: userId(project.manager), ProjectCreatorUserId: superUser, AllowAttachments: project['allows attachments'],
            AttachmentStorageType: storages.indexOf(project['attachment storage']), SvnRepositoryUrl: '', AllowIssueVoting: project['allows voting'],
        });
        const list = (table: string, column: string, names: string[], more: (index: number) => Record<string, Cell> = () => ({})) =>
            new Map(names.map((name, i) => [name, add(table, { ProjectId, [`${column}Name`]: name, [`${column}ImageUrl`]: '', SortOrder: i + 1, ...more(i) })]));
        const ids = {
            project: new Map([['id', ProjectId]]),
            statuses: list('BugNet_ProjectStatus', 'Status', project.statuses.map(s => s.name), i => ({ IsClosedState: project.statuses[i].closed ?? false })),
            priorities: list('BugNet_ProjectPriorities', 'Priority', project.priorities),
            types: list('BugNet_ProjectIssueTypes', 'IssueType', project['issue types']),
            resolutions: list('BugNet_ProjectResolutions', 'Resolution', project.resolutions),
            milestones: list('BugNet_ProjectMilestones', 'Milestone', project.milestones.map(m => m.name), i => {
                const { due, released, completed, notes } = project.milestones[i];
                return {
                    DateCreated: day({ days: -90 }), MilestoneDueDate: due ? day(due) : null, MilestoneReleaseDate: released ? day(released) : null,
                    MilestoneNotes: notes ?? '', MilestoneCompleted: completed ?? false,
                };
            }),
            categories: new Map<string, number>(),
            fields: new Map<string, number>(),
        };
        lists.set(project.name, ids);
        for (const category of project.categories) {
            ids.categories.set(category.name, add('BugNet_ProjectCategories', {
                ProjectId, CategoryName: category.name, ParentCategoryId: category.parent ? ids.categories.get(category.parent)! : 0, Disabled: category.disabled ?? false,
            }));
        }
        for (const field of project['custom fields']) {
            const CustomFieldId = add('BugNet_ProjectCustomFields', {
                ProjectId, CustomFieldName: field.name, CustomFieldRequired: field.required ?? false, CustomFieldDataType: dataTypes.indexOf(field['data type']),
                CustomFieldTypeId: fieldTypes.indexOf(field.type),
            });
            ids.fields.set(field.name, CustomFieldId);
            field.options?.forEach((option, i) => add('BugNet_ProjectCustomFieldSelections',
                { CustomFieldId, CustomFieldSelectionValue: option, CustomFieldSelectionName: option, CustomFieldSelectionSortOrder: i + 1 }));
        }

        const roles = new Map<string, number>();
        const addRole = (name: string, description: string, granted: string[], auto = false) => {
            const RoleId = add('BugNet_Roles', { ProjectId, RoleName: name, RoleDescription: description, AutoAssign: auto });
            roles.set(name, RoleId);
            for (const permission of granted) insert('BugNet_RolePermissions', { PermissionId: permissionIds[permission], RoleId });
        };
        for (const [name, granted] of Object.entries(seed['default roles'])) addRole(name, name, granted);
        for (const role of project['extra roles'] ?? []) addRole(role.name, role.description, role.permissions, role['auto assigned']);
        for (const [name, names] of Object.entries(project.members)) {
            insert('BugNet_UserProjects', { UserId: userId(name), ProjectId, DateCreated: day({ days: -90 }) });
            for (const role of names) insert('BugNet_UserRoles', { UserId: userId(name), RoleId: roles.get(role)! });
        }
        for (const name of project['notified users']) insert('BugNet_ProjectNotifications', { ProjectId, UserId: userId(name) });

        if (project.defaults) {
            const { values } = project.defaults;
            const id = (map: Map<string, number>, name: string | undefined): number => name === undefined ? 0 : map.get(name)!;
            insert('BugNet_DefaultValues', {
                ProjectId, DefaultType: id(ids.types, values['Type']), StatusId: id(ids.statuses, values['Status']), IssueOwnerUserId: user(values['Owned by']),
                IssuePriorityId: id(ids.priorities, values['Priority']), IssueAffectedMilestoneId: id(ids.milestones, values['Affected milestone']),
                IssueAssignedUserId: user(values['Assigned to']), IssueVisibility: 0, IssueCategoryId: id(ids.categories, values['Category']),
                IssueDueDate: values['Due date'] ? Number(values['Due date']) : null, IssueProgress: 0, IssueMilestoneId: id(ids.milestones, values['Milestone']),
                IssueEstimation: 0, IssueResolutionId: id(ids.resolutions, values['Resolution']),
            });
            insert('BugNet_DefaultValuesVisibility', {
                ProjectId, ...Object.fromEntries(Object.entries(visibility).flatMap(([field, column]) => [
                    [`${column}Visibility`, !project.defaults!['hidden on new'].includes(field)],
                    [`${column}EditVisibility`, !project.defaults!['hidden on existing'].includes(field)],
                ])),
            });
        }

        const queryFields: Record<string, [string, Map<string, number> | 'user']> = {
            'Type': ['IssueTypeId', ids.types], 'Status': ['IssueStatusId', ids.statuses], 'Priority': ['IssuePriorityId', ids.priorities],
            'Assigned': ['IssueAssignedUserId', 'user'],
        };
        for (const query of project.queries) {
            const QueryId = add('BugNet_Queries', { UserId: userId(query.owner), ProjectId, QueryName: query.name, IsPublic: query.public ?? false });
            for (const clause of query.clauses) {
                const base = { QueryId, BooleanOperator: clause.join, ComparisonOperator: comparisons[clause.compare] };
                if (clause['custom field']) {
                    insert('BugNet_QueryClauses', {
                        ...base, FieldName: clause['custom field'], FieldValue: clause.value, DataType: sqlTypes.text, CustomFieldId: ids.fields.get(clause['custom field'])!,
                    });
                    continue;
                }
                const [FieldName, values] = queryFields[clause.field!];
                insert('BugNet_QueryClauses', values === 'user' ? { ...base, FieldName, FieldValue: userId(clause.value), DataType: sqlTypes.user }
                    : { ...base, FieldName, FieldValue: String(values.get(clause.value)!), DataType: sqlTypes.int });
            }
        }
    }

    const issueIds = new Map<string, number>();
    for (const issue of seed.issues) {
        const ids = lists.get(issue.project)!;
        const id = (list: string, name: string | undefined): Cell => name === undefined ? null : ids[list].get(name)!;
        const created = `${day(issue.created)}T${issue.created.time}:00`;
        const IssueId = add('BugNet_Issues', {
            IssueTitle: issue.title, IssueDescription: issue.description, IssueStatusId: id('statuses', issue.status), IssuePriorityId: id('priorities', issue.priority),
            IssueTypeId: id('types', issue.type), IssueCategoryId: id('categories', issue.category), ProjectId: ids.project.get('id')!,
            IssueAffectedMilestoneId: id('milestones', issue['affected milestone']), IssueResolutionId: id('resolutions', issue.resolution),
            IssueCreatorUserId: userId(issue.creator), IssueAssignedUserId: user(issue.assigned), IssueOwnerUserId: user(issue.owner),
            IssueDueDate: issue.due ? day(issue.due) : null, IssueMilestoneId: id('milestones', issue.milestone), IssueVisibility: issue.private ? 1 : 0,
            IssueEstimation: issue.estimation ?? 0, IssueProgress: issue.progress ?? 0, DateCreated: created, LastUpdate: created,
            LastUpdateUserId: userId(issue.creator), Disabled: issue.deleted ?? false,
        });
        issueIds.set(issue.title, IssueId);
        const at = (row: { days: number; time: string }): string => `${day(row)}T${row.time}:00`;
        for (const name of issue.votes ?? []) insert('BugNet_IssueVotes', { IssueId, UserId: userId(name), DateCreated: created });
        for (const name of issue.subscribers ?? []) insert('BugNet_IssueNotifications', { IssueId, UserId: userId(name) });
        for (const [name, value] of Object.entries(issue['custom fields'] ?? {})) {
            const text = typeof value === 'boolean' ? (value ? 'True' : 'False') : typeof value === 'string' ? value : day(value);
            insert('BugNet_ProjectCustomFieldValues', { IssueId, CustomFieldId: ids.fields.get(name)!, CustomFieldValue: text });
        }
        for (const comment of issue.comments ?? [])
            add('BugNet_IssueComments', { IssueId, DateCreated: at(comment), Comment: comment.text, UserId: userId(comment.author) });
        for (const entry of issue['time entries'] ?? []) {
            const IssueCommentId = entry.comment ? add('BugNet_IssueComments', { IssueId, DateCreated: at(entry), Comment: entry.comment, UserId: userId(entry.user) }) : 0;
            insert('BugNet_IssueWorkReports', { IssueId, WorkDate: day(entry), Duration: entry.hours, IssueCommentId, UserId: userId(entry.user) });
        }
        for (const file of issue.attachments ?? []) {
            const Attachment = seedFile(file.file);
            insert('BugNet_IssueAttachments', {
                IssueId, FileName: file.file, Description: file.description, FileSize: Attachment.length, ContentType: file['content type'],
                DateCreated: at(file), UserId: userId(file.creator), Attachment,
            });
        }
        for (const row of fullHistory(issue))
            insert('BugNet_IssueHistory', { IssueId, FieldChanged: row.item, OldValue: row.old, NewValue: row.new, DateCreated: at(row), UserId: userId(row.user) });
        for (const row of issue.revisions ?? []) {
            insert('BugNet_IssueRevisions', {
                Revision: row.revision, IssueId, Repository: row.repository, RevisionAuthor: row.author, RevisionDate: day(row.date), RevisionMessage: row.message,
                DateCreated: day(row.date), Branch: row.branch, Changeset: row.changeset,
            });
        }
    }
    for (const link of seed['issue links']) {
        insert('BugNet_RelatedIssues', {
            PrimaryIssueId: issueIds.get(link.from)!, SecondaryIssueId: issueIds.get(link.to)!, RelationType: link.kind === 'parent' ? 0 : 1,
        });
    }
    return batches.join('\n') + '\n';
}

export const unknownPermissions = (): string[] => permissions.filter(name => permissionIds[name] === undefined);

if (import.meta.main) {
    const folder = process.argv[2];
    if (!folder) throw new Error('name a folder for old-database.sql and expected-facts.json');
    const seed = loadSeed();
    const today = new Date(new Date().toISOString().slice(0, 10));
    mkdirSync(folder, { recursive: true });
    writeFileSync(join(folder, 'old-database.sql'), oldDatabaseSql(seed, today));
    writeFileSync(join(folder, 'expected-facts.json'), JSON.stringify({ today: today.toISOString().slice(0, 10), facts: expectedFacts(seed) }));
}
