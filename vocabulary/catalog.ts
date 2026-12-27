// every name a journey may use. See README.md in this folder

export type FieldKind = 'text' | 'rich text' | 'date' | 'choice' | 'many' | 'tick' | 'file';
export type Target = 'project' | 'issue' | 'user' | 'milestone' | 'query';

export interface List {
    columns: string[];
    buttons?: string[];
    // rows can be ticked for a bulk change
    ticks?: boolean;
    // column names also come from the project's custom fields
    customColumns?: boolean;
}

export interface Screen {
    // what "open" needs. false: the screen is part of another one and cannot be opened alone
    open: Target[] | false;
    optional?: Target[];
    fields?: Record<string, FieldKind>;
    buttons?: string[];
    downloads?: string[];
    values?: string[];
    lists?: Record<string, List>;
    customFields?: boolean;
}

const editRow = ['Edit', 'Save row', 'Cancel row', 'Delete'];
const orderedRow = [...editRow, 'Move up', 'Move down'];
const linkedIssues: List = { columns: ['Id', 'Title', 'Status', 'Resolution'], buttons: ['Title', 'Remove'] };
const summary: List = { columns: ['Name', 'Open issues'], buttons: ['Name'] };
const milestoneIssues = ['Id', 'Title', 'Category', 'Assigned to', 'Type', 'Status', 'Priority'];
const sortBy = (columns: string[]) => columns.map(column => `Sort by ${column}`);

const resultColumns = ['Id', 'Title', 'Project', 'Votes', 'Category', 'Creator', 'Owner', 'Assigned', 'Type', 'Milestone',
    'Affected milestone', 'Status', 'Priority', 'Resolution', 'Due date', 'Estimation', 'Progress', 'Time logged', 'Created',
    'Last update', 'Last update user'];
const pager = ['Next page', 'Previous page', 'Go to page'];

const issueFields: Record<string, FieldKind> = {
    'Title': 'text', 'Status': 'choice', 'Owned by': 'choice', 'Priority': 'choice', 'Affected milestone': 'choice',
    'Assigned to': 'choice', 'Category': 'choice', 'Due date': 'date', 'Type': 'choice', 'Percent complete': 'text',
    'Milestone': 'choice', 'Estimation': 'text', 'Resolution': 'choice', 'Private': 'tick', 'Description': 'rich text',
};

const defaultRows = ['Status', 'Owned by', 'Priority', 'Affected milestone', 'Assigned to', 'Private', 'Category',
    'Due date', 'Type', 'Percent complete', 'Milestone', 'Estimation', 'Resolution'];
const shownTicks = Object.fromEntries(defaultRows.flatMap(name =>
    [[`${name}: shown on new issues`, 'tick'], [`${name}: shown on existing issues`, 'tick']])) as Record<string, FieldKind>;

export const permissions = ['Add issues', 'Edit issues', 'Delete issues', 'Edit issue descriptions', 'Edit issue titles',
    'Change issue status', 'Add comments', 'Delete comments', 'Edit comments', 'Edit own comments', 'Add attachments',
    'Delete attachments', 'Add sub issues', 'Add related issues', 'Add parent issues', 'Delete sub issues',
    'Delete related issues', 'Close issues', 'Assign issues', 'Subscribe issues', 'Add time entries', 'Delete time entries',
    'Delete parent issues', 'Re-open issues', 'Add queries', 'Edit queries', 'Delete queries', 'Edit project',
    'Delete project', 'Clone project', 'Create project'];

export const screens: Record<string, Screen> = {
    // on every page
    'navigation': {
        open: false,
        fields: { 'Search': 'text', 'Current project': 'choice' },
        buttons: ['Search', 'Home', 'My issues', 'Project summary', 'Roadmap', 'Change log', 'Calendar', 'Issues', 'Queries',
            'New issue', 'Edit project', 'Projects', 'User accounts', 'Application configuration', 'Log viewer',
            'Register', 'Log in', 'View profile', 'Manage account', 'Log out'],
        values: ['Signed-in name'],
    },
    'home': {
        open: [],
        values: ['Application title', 'Welcome message', 'Notice'],
        lists: {
            'Projects': {
                columns: ['Name', 'Code', 'Managed by', 'Description', 'Open issues', 'Next milestone due', 'Milestone complete'],
                buttons: ['Name', 'Project summary', 'Queries', 'Change log', 'Roadmap', 'Calendar', 'New issue', 'Edit project',
                    'All', 'Created recently', 'Updated recently', 'Assigned to me'],
            },
        },
    },

    // account
    'log in': {
        open: [],
        fields: { 'Username': 'text', 'Password': 'text', 'Remember me': 'tick' },
        buttons: ['Log in', 'Forgot your password?'],
    },
    'register': {
        open: [],
        fields: { 'Username': 'text', 'Email': 'text', 'First name': 'text', 'Last name': 'text', 'Display name': 'text',
            'Password': 'text', 'Confirm password': 'text' },
        buttons: ['Register'],
    },
    'account verification': { open: false, values: ['Result'] },
    'forgot password': { open: [], fields: { 'Username': 'text' }, buttons: ['Submit'] },
    'password reset': {
        open: false,
        fields: { 'Password': 'text', 'Confirm password': 'text' },
        buttons: ['Submit'],
    },
    'password reset done': { open: false, values: ['Result'] },
    'manage account': {
        open: [],
        fields: { 'Current password': 'text', 'New password': 'text', 'Confirm new password': 'text' },
        buttons: ['Change password'],
    },
    'my profile': {
        open: [],
        fields: { 'Username': 'text', 'First name': 'text', 'Last name': 'text', 'Display name': 'text', 'Email': 'text',
            'Issue page size': 'choice', 'Receive email notifications': 'tick', 'All projects': 'many', 'Notified projects': 'many' },
        buttons: ['Save details', 'Save preferences', 'Save notifications', 'Add project', 'Remove project', 'Return'],
    },

    // issues
    'issue list': {
        open: ['project'],
        fields: { 'View': 'choice' },
    },
    'my issues': {
        open: [],
        fields: { 'Projects': 'many', 'View': 'choice', 'Exclude closed issues': 'tick' },
        values: ['Display name', 'Assigned count', 'Created count', 'Owned count', 'Monitored count', 'Closed count'],
    },
    // the shared grid on: issue list, my issues, query, queries
    'issue results': {
        open: false,
        fields: {
            'Set category': 'choice', 'Set owner': 'choice', 'Set milestone': 'choice', 'Set affected milestone': 'choice',
            'Set type': 'choice', 'Set resolution': 'choice', 'Set priority': 'choice', 'Set status': 'choice',
            'Set assigned': 'choice', 'Set due date': 'date', 'Clear due date': 'tick', 'Shown columns': 'many', 'Rows per page': 'choice',
        },
        buttons: ['Edit properties', 'Save properties', 'Select columns', 'Save columns', 'RSS', 'Tick all', ...pager],
        downloads: ['Export'],
        values: ['No results text', 'Row summary'],
        lists: {
            'Issues': {
                columns: resultColumns,
                buttons: ['Id', 'Title', ...sortBy(resultColumns)],
                ticks: true,
                customColumns: true,
            },
        },
    },
    'new issue': {
        open: ['project'],
        fields: { ...issueFields, 'Notify owner': 'tick', 'Notify assigned': 'tick', 'Attachment': 'file', 'Attachment description': 'text' },
        buttons: ['Save', 'Save and return', 'Cancel'],
        customFields: true,
    },
    'issue': {
        open: ['issue'],
        fields: issueFields,
        buttons: ['Save', 'Save and return', 'Cancel', 'Delete', 'Vote', 'Edit title', 'Edit description'],
        values: ['Id', 'Title', 'Description', 'Votes', 'Voted', 'Created by', 'Created on', 'Updated by', 'Updated on', 'Time logged'],
        customFields: true,
    },
    'issue comments': {
        open: ['issue'],
        fields: { 'New comment': 'rich text', 'Edited comment': 'rich text' },
        buttons: ['Add comment', 'Save edited comment', 'Cancel edit'],
        values: ['Empty text'],
        lists: { 'Comments': { columns: ['Author', 'Date', 'Comment'], buttons: ['Edit', 'Delete', 'Permalink'] } },
    },
    'issue attachments': {
        open: ['issue'],
        fields: { 'File': 'file', 'Description': 'text' },
        buttons: ['Add attachment'],
        values: ['Empty text'],
        lists: { 'Attachments': { columns: ['Name', 'Size', 'Description', 'Creator', 'Created'], buttons: ['Name', 'Delete'] } },
    },
    'issue history': {
        open: ['issue'],
        values: ['Empty text'],
        lists: { 'Changes': { columns: ['Date modified', 'User', 'Item changed', 'Previous value', 'New value'] } },
    },
    'issue notifications': {
        open: ['issue'],
        fields: { 'Project users': 'choice', 'Notified users': 'choice' },
        buttons: ['Add user', 'Remove user', 'Receive notifications', "Don't receive notifications"],
        lists: { 'People notified': { columns: ['Name'] } },
    },
    'issue sub issues': {
        open: ['issue'], fields: { 'Issue id': 'text' }, buttons: ['Add sub issue'], values: ['Empty text'],
        lists: { 'Sub issues': linkedIssues },
    },
    'issue parent issues': {
        open: ['issue'], fields: { 'Issue id': 'text' }, buttons: ['Add parent issue'], values: ['Empty text'],
        lists: { 'Parent issues': linkedIssues },
    },
    'issue related issues': {
        open: ['issue'], fields: { 'Issue id': 'text' }, buttons: ['Add related issue'], values: ['Empty text'],
        lists: { 'Related issues': linkedIssues },
    },
    'issue revisions': {
        open: ['issue'],
        values: ['Empty text'],
        lists: { 'Revisions': { columns: ['Revision', 'Author', 'Revision date', 'Repository', 'Message'] } },
    },
    'issue time': {
        open: ['issue'],
        fields: { 'Date': 'date', 'Duration': 'text', 'Comment': 'rich text' },
        buttons: ['Add time entry'],
        values: ['Empty text', 'Total hours'],
        lists: { 'Time entries': { columns: ['Date', 'Hours', 'User', 'Comment'], buttons: ['Remove'] } },
    },
    'issue search': {
        open: [],
        fields: {
            'Search': 'text', 'Search title': 'tick', 'Search description': 'tick', 'Search comments': 'tick',
            'Exclude closed issues': 'tick',
        },
        buttons: ['Search'],
        values: ['Result text'],
        lists: {
            'Projects found': { columns: ['Project', 'Issue count'], buttons: ['Project', 'Issue count'] },
            'Issues found': { columns: [...milestoneIssues, 'Project'], buttons: ['Id', 'Title', ...sortBy(milestoneIssues)] },
            'Comments found': { columns: ['Creator', 'Date', 'Comment', 'Issue'], buttons: sortBy(['Creator', 'Date', 'Comment']) },
        },
    },

    // projects
    'project summary': {
        open: ['project'],
        values: ['Project name', 'Project code'],
        buttons: ['RSS by category', 'RSS by assignee', 'RSS by status', 'RSS by milestone', 'RSS by priority', 'RSS by type'],
        lists: {
            'By milestone': { columns: ['Name', 'Open issues', 'Percent'], buttons: ['Name'] },
            'By category': summary,
            'By assignee': summary,
            'By status': { columns: ['Name', 'Issues', 'Percent'], buttons: ['Name'] },
            'By priority': summary,
            'By type': summary,
        },
    },
    'roadmap': {
        open: ['project'],
        values: ['Project name', 'Project code'],
        lists: {
            'Milestones': { columns: ['Milestone', 'Notes', 'Due date', 'Progress'], buttons: ['Milestone'] },
            'Issues': {
                columns: [...milestoneIssues, 'Due date', 'Milestone'],
                buttons: ['Id', 'Title', ...sortBy([...milestoneIssues, 'Due date'])],
            },
        },
    },
    'change log': {
        open: ['project'],
        values: ['Project name', 'Project code'],
        buttons: ['Most recent', 'First to last', 'Top 5 milestones', 'All milestones'],
        lists: {
            'Milestones': { columns: ['Milestone', 'Notes', 'Release date', 'Issue count'], buttons: ['Milestone', 'Issue count', 'Release notes'] },
            'Issues': {
                columns: [...milestoneIssues, 'Resolution', 'Milestone'],
                buttons: ['Id', 'Title', ...sortBy([...milestoneIssues, 'Resolution'])],
            },
        },
    },
    'release notes': {
        open: ['project', 'milestone'],
        fields: { 'Copy of the notes': 'text' },
        values: ['Project name', 'Milestone name'],
        lists: { 'Issues': { columns: ['Type', 'Issue'] } },
    },
    'calendar': {
        open: ['project'],
        fields: { 'View': 'choice', 'Go to date': 'date', 'Period': 'choice' },
        buttons: ['Go', 'Previous', 'Next'],
        values: ['Project name', 'Project code', 'Shown period'],
        lists: { 'Entries': { columns: ['Date', 'Text'], buttons: ['Text'] } },
    },
    'queries': {
        open: ['project'],
        fields: { 'Query': 'choice' },
        buttons: ['Perform query', 'Add query', 'Edit query', 'Delete query'],
        values: ['Project name', 'Project code'],
    },
    'query': {
        open: ['project'],
        optional: ['query'],
        // clause fields apply to one clause: the step names it with "clause", counted from 1
        fields: { 'Joined by': 'choice', 'Field': 'choice', 'Comparison': 'choice', 'Value': 'text', 'Query name': 'text', 'Public': 'tick' },
        buttons: ['Add clause', 'Remove clause', 'Perform query', 'Save query', 'Back to query list'],
        values: ['Project name', 'Project code', 'Clause count'],
    },

    // project administration
    'project list': {
        open: [],
        fields: { 'View': 'choice' },
        buttons: ['Create new project', 'Clone project'],
        lists: {
            'Projects': { columns: ['Project', 'Description', 'Project manager', 'Created', 'Created by', 'Disabled'], buttons: ['Project', ...sortBy(['Project', 'Description', 'Project manager', 'Created', 'Created by', 'Disabled'])] },
        },
    },
    // the wizard shows the project screens below, in order. A step names the inner screen for its fields
    'new project': {
        open: [],
        fields: { 'Skip the introduction next time': 'tick' },
        buttons: ['Next', 'Back', 'Cancel'],
        values: ['Step title'],
    },
    'clone project': {
        open: [],
        fields: { 'Existing project': 'choice', 'New project name': 'text' },
        buttons: ['Clone', 'Cancel'],
    },
    'project details': {
        open: ['project'],
        fields: {
            'Name': 'text', 'Description': 'rich text', 'Code': 'text', 'Manager': 'choice', 'Allow issue voting': 'tick',
            'Image': 'file', 'Access type': 'choice', 'Allow attachments': 'tick', 'Storage type': 'choice', 'Upload path': 'text',
            'Name of the clone': 'text',
        },
        buttons: ['Save', 'Delete project', 'Disable project', 'Restore project', 'Remove image', 'Clone project', 'Confirm clone', 'Cancel clone'],
    },
    'project categories': {
        open: ['project'],
        fields: { 'Name': 'text', 'What happens to the issues': 'choice', 'Existing category': 'choice', 'New category': 'text' },
        // add and rename use the Name field. Delete asks what happens to the issues
        buttons: ['Add category', 'Confirm delete', 'Cancel delete'],
        lists: { 'Categories': { columns: ['Name', 'Parent'], buttons: ['Rename', 'Delete', 'Add below', 'Move below'] } },
    },
    'project statuses': {
        open: ['project'],
        fields: { 'Name': 'text', 'Is closed state': 'tick', 'Image': 'choice', 'Edited name': 'text', 'Edited is closed state': 'tick', 'Edited image': 'choice' },
        buttons: ['Add status'],
        lists: { 'Statuses': { columns: ['Status', 'Is closed state'], buttons: orderedRow } },
    },
    'project priorities': {
        open: ['project'],
        fields: { 'Name': 'text', 'Image': 'choice', 'Edited name': 'text', 'Edited image': 'choice' },
        buttons: ['Add priority'],
        lists: { 'Priorities': { columns: ['Priority'], buttons: orderedRow } },
    },
    'project milestones': {
        open: ['project'],
        fields: {
            'Name': 'text', 'Image': 'choice', 'Due date': 'date', 'Release date': 'date', 'Completed': 'tick', 'Notes': 'text',
            'Edited name': 'text', 'Edited image': 'choice', 'Edited due date': 'date', 'Edited release date': 'date',
            'Edited completed': 'tick', 'Edited notes': 'text',
        },
        buttons: ['Add milestone'],
        lists: { 'Milestones': { columns: ['Milestone', 'Due date', 'Release date', 'Is completed', 'Notes'], buttons: orderedRow } },
    },
    'project issue types': {
        open: ['project'],
        fields: { 'Name': 'text', 'Image': 'choice', 'Edited name': 'text', 'Edited image': 'choice' },
        buttons: ['Add issue type'],
        lists: { 'Issue types': { columns: ['Issue type'], buttons: orderedRow } },
    },
    'project resolutions': {
        open: ['project'],
        fields: { 'Name': 'text', 'Image': 'choice', 'Edited name': 'text', 'Edited image': 'choice' },
        buttons: ['Add resolution'],
        lists: { 'Resolutions': { columns: ['Resolution'], buttons: orderedRow } },
    },
    'project members': {
        open: ['project'],
        fields: { 'All users': 'many', 'Selected users': 'many', 'Username': 'choice', 'All roles': 'choice', 'Assigned roles': 'choice' },
        buttons: ['Add user', 'Remove user', 'Add role', 'Remove role'],
    },
    'project roles': {
        open: ['project'],
        fields: {
            'Role name': 'text', 'Description': 'text', 'Auto assignment': 'tick',
            ...Object.fromEntries(permissions.map(name => [name, 'tick' as const])),
        },
        buttons: ['Add new role', 'Save role', 'Cancel', 'Delete role'],
        lists: { 'Roles': { columns: ['Name', 'Description', 'Auto assignment'], buttons: ['Edit'] } },
    },
    'project notifications': {
        open: ['project'],
        fields: { 'All users': 'many', 'Notified users': 'many' },
        buttons: ['Add user', 'Remove user'],
    },
    'project custom fields': {
        open: ['project'],
        fields: {
            'Name': 'text', 'Field type': 'choice', 'Data type': 'choice', 'Required': 'tick',
            'Edited name': 'text', 'Edited field type': 'choice', 'Edited data type': 'choice', 'Edited required': 'tick',
            'Option name': 'text', 'Option value': 'text', 'Edited option name': 'text', 'Edited option value': 'text',
        },
        buttons: ['Add custom field', 'Add option'],
        lists: {
            'Custom fields': { columns: ['Field', 'Field type', 'Data type', 'Required'], buttons: editRow },
            'Options': { columns: ['Name', 'Value'], buttons: orderedRow },
        },
    },
    'project defaults': {
        open: ['project'],
        fields: {
            'Status': 'choice', 'Owned by': 'choice', 'Priority': 'choice', 'Affected milestone': 'choice', 'Assigned to': 'choice',
            'Private': 'tick', 'Category': 'choice', 'Due date': 'text', 'Type': 'choice', 'Percent complete': 'text',
            'Milestone': 'choice', 'Estimation': 'text', 'Resolution': 'choice', 'Notify owner': 'tick', 'Notify assigned': 'tick',
            ...shownTicks,
        },
        buttons: ['Save'],
    },

    // users
    'user list': {
        open: [],
        fields: { 'Search': 'text', 'Search by': 'choice', 'Rows per page': 'choice' },
        buttons: ['Search', 'Filter by letter', 'Create new user', ...pager],
        values: ['Row summary'],
        lists: {
            'Users': {
                columns: ['Username', 'Name', 'Email', 'Created', 'Authorized'],
                buttons: ['Edit', 'Delete', 'Manage roles', ...sortBy(['Username', 'Name', 'Email', 'Created', 'Authorized'])],
            },
        },
    },
    'new user': {
        open: [],
        fields: { 'Username': 'text', 'First name': 'text', 'Last name': 'text', 'Display name': 'text', 'Email': 'text',
            'Random password': 'tick', 'Password': 'text', 'Confirm password': 'text', 'Active user': 'tick' },
        buttons: ['Add new user', 'Back to user list'],
    },
    'user details': {
        open: ['user'],
        fields: { 'Username': 'text', 'First name': 'text', 'Last name': 'text', 'Display name': 'text', 'Email': 'text',
            'Locked out': 'tick', 'Authorized': 'tick', 'Online': 'tick' },
        buttons: ['Save', 'Authorize user', 'Unauthorize user', 'Unlock user', 'Back to user list'],
    },
    'user roles': {
        open: ['user'],
        fields: { 'Super users': 'tick', 'Project': 'choice', 'Roles': 'many' },
        buttons: ['Save', 'Back to user list'],
    },
    'user password': {
        open: ['user'],
        fields: { 'New password': 'text', 'Confirm password': 'text' },
        buttons: ['Change password', 'Reset password', 'Back to user list'],
    },
    'user profile': {
        open: ['user'],
        fields: { 'First name': 'text', 'Last name': 'text', 'Display name': 'text' },
        buttons: ['Save', 'Back to user list'],
    },
    'user delete': { open: ['user'], buttons: ['Unauthorize this account', 'Delete this user', 'Back to user list'] },

    // host administration
    'settings basic': {
        open: [],
        fields: { 'Title': 'text', 'Welcome message': 'rich text', 'Default url': 'text', 'Enable gravatar': 'tick' },
        buttons: ['Update settings'],
    },
    'settings authentication': {
        open: [],
        fields: { 'User account source': 'choice', 'Domain path': 'text', 'Domain username': 'text', 'Domain password': 'text',
            'User registration': 'choice', 'Anonymous access': 'choice' },
        buttons: ['Update settings'],
    },
    'settings mail': {
        open: [],
        fields: { 'Server': 'text', 'Port': 'text', 'Host email': 'text', 'SSL': 'tick', 'Enable authentication': 'tick', 'Username': 'text',
            'Password': 'text', 'Domain': 'text', 'Email format': 'choice', 'Email template root': 'text' },
        buttons: ['Update settings', 'Test'],
    },
    'settings logging': {
        open: [],
        fields: { 'Email error messages': 'tick', 'From address': 'text' },
        buttons: ['Update settings'],
    },
    'settings notifications': { open: [], fields: { 'Admin notification user': 'choice' }, buttons: ['Update settings'] },
    'settings attachments': {
        open: [],
        fields: { 'Allowed file extensions': 'text', 'File size limit': 'text' },
        buttons: ['Update settings'],
    },
    'log viewer': {
        open: [],
        fields: { 'Filter by': 'choice' },
        buttons: ['Clear log'],
        // the log's rows depend on what the server did, so only their presence is read
        values: ['Has entries'],
    },

    // where a refused or failed request ends
    'access denied': { open: false },
    'not found': { open: false },
    'something missing': { open: false },
    'session expired': { open: false },
    'error': { open: false },
};

// the choices that are the same in every project. All other choices come from the data
const issueViews = ['Assigned to you', 'Created by you', 'Owned by you'];
const fieldTypes = ['Text', 'Drop Down List', 'Date', 'Rich Text', 'Yes / No', 'User List'];
const dataTypes = ['String', 'Integer', 'Double', 'Date', 'Currency'];
const pageSizes = ['5', '10', '15', '25', '50', '75', '100', '250'];
export const fixedOptions: Record<string, string[]> = {
    'issue list: View': ['Relevant to you', ...issueViews, 'All issues', 'Open issues', 'Closed issues'],
    'my issues: View': [...issueViews, 'Monitored by you', 'Closed by you'],
    'my profile: Issue page size': pageSizes,
    'issue results: Rows per page': pageSizes,
    'issue results: Shown columns': resultColumns.slice(2),
    'user list: Rows per page': pageSizes,
    'user list: Search by': ['Username', 'Email'],
    'calendar: View': ['Issue due dates', 'Milestone due dates'],
    'calendar: Period': ['Month', 'Week'],
    'query: Joined by': ['AND', 'AND (', 'OR', 'OR (', 'AND NOT', 'OR NOT', ')'],
    'query: Field': ['Issue Id', 'Title', 'Description', 'Type', 'Category', 'Priority', 'Milestone', 'Status', 'Assigned', 'Owner', 'Creator',
        'Date Created', 'Last Update', 'Resolution', 'Affected Milestone', 'Due Date', 'Votes', 'Progress', 'Estimation', 'Time Logged', 'Custom Fields'],
    'query: Comparison': ['EQUALS', 'NOT EQUALS', 'LIKE', 'GREATER THAN', 'GREATER THAN EQUALS', 'LESS THAN', 'LESS THAN EQUALS'],
    'project list: View': ['All', 'Active', 'Inactive'],
    'project details: Access type': ['Public', 'Private'],
    'project details: Storage type': ['Database', 'File system'],
    'project categories: What happens to the issues': ['Delete the issues', 'Move to an existing category', 'Move to a new category'],
    'project custom fields: Field type': fieldTypes,
    'project custom fields: Edited field type': fieldTypes,
    'project custom fields: Data type': dataTypes,
    'project custom fields: Edited data type': dataTypes,
    'settings authentication: User account source': ['None', 'Windows SAM', 'Active Directory'],
    'settings authentication: User registration': ['None', 'Public', 'Verified'],
    'settings authentication: Anonymous access': ['Enable', 'Disable'],
    'settings mail: Email format': ['Text', 'HTML'],
    'log viewer: Filter by': ['Error', 'Warning', 'Info', 'Debug'],
};

// buttons that need a "value": a page number, a letter or the name of the new parent
export const buttonsWithValue = ['Go to page', 'Filter by letter', 'Move below'];

// a visitor is not signed in. Every other role signs in before the first step
export const roles = ['visitor', 'super user', 'project administrator', 'read only', 'reporter', 'developer', 'quality assurance'] as const;
export type Role = typeof roles[number];

export const feeds = ['by milestone', 'by category', 'by status', 'by priority', 'by type', 'by assignee', 'filtered', 'relevant',
    'assigned', 'owned', 'created', 'all', 'query', 'open', 'monitored', 'closed'] as const;

// operations of the web service, with their inputs
export const services: Record<string, string[]> = {
    'is valid issue': ['issue'],
    'add revision': ['issue', 'revision', 'repository', 'author', 'date', 'message', 'changeset', 'branch'],
    'add attachment': ['issue', 'user', 'file', 'description'],
    'rename category': ['project', 'category', 'name'],
    'move category': ['project', 'category', 'parent'],
    'list categories': ['project'],
    'add category': ['project', 'name', 'parent'],
    'delete category': ['project', 'category'],
    'list resolutions': ['project'],
    'list milestones': ['project'],
    'list issue types': ['project'],
    'list priorities': ['project'],
    'list statuses': ['project'],
    'find project': ['code'],
    'list issues': ['project', 'filter'],
};

// saved facts. After each step the recorder reports each fact that was added, changed or removed
export const facts: Record<string, string[]> = {
    'user': ['username', 'first name', 'last name', 'display name', 'email', 'authorized', 'locked out', 'super user',
        'wants email', 'issue page size'],
    // times: how often the password changed since the journey began
    'password changed': ['user', 'times'],
    'project': ['name', 'code', 'description', 'manager', 'access type', 'disabled', 'allows attachments', 'attachment storage',
        'allows voting', 'has image'],
    'member': ['project', 'user', 'roles'],
    'role': ['project', 'name', 'description', 'auto assigned', 'permissions'],
    'category': ['project', 'name', 'parent', 'disabled'],
    'status': ['project', 'name', 'order', 'closed'],
    'priority': ['project', 'name', 'order'],
    'milestone': ['project', 'name', 'order', 'due', 'released', 'completed', 'notes'],
    'issue type': ['project', 'name', 'order'],
    'resolution': ['project', 'name', 'order'],
    'custom field': ['project', 'name', 'type', 'data type', 'required', 'options'],
    'project default': ['project', 'field', 'value', 'shown on new', 'shown on existing'],
    'project notification': ['project', 'user'],
    'issue': ['project', 'title', 'description', 'status', 'closed', 'priority', 'type', 'category', 'milestone', 'affected milestone',
        'resolution', 'creator', 'owner', 'assigned', 'due', 'private', 'estimation', 'progress', 'deleted', 'votes', 'custom fields'],
    'comment': ['issue', 'author', 'text'],
    'attachment': ['issue', 'name', 'description', 'size', 'content type', 'content hash', 'creator'],
    'history': ['issue', 'user', 'item', 'old', 'new'],
    'subscription': ['issue', 'user'],
    'issue link': ['kind', 'from', 'to'],
    'revision': ['issue', 'revision', 'repository', 'author', 'date', 'message', 'changeset', 'branch'],
    'time entry': ['issue', 'user', 'date', 'hours', 'comment'],
    'query': ['project', 'owner', 'name', 'public', 'clauses'],
    'setting': ['name', 'value'],
    'log cleared': ['times'],
};
