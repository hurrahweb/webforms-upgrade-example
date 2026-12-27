import type { Role } from './catalog.ts';

// text to type. repeat makes an over-long value. days is a date counted from today in UTC, written as M/d/yyyy.
// issueId is the number that the app gave to the issue with this title
export type Text = string | { repeat: string; times: number } | { days: number } | { issueId: string };

// one existing record by its name, a record that does not exist, or a bad id typed into the address
export type Ref = string | { missing: true } | { badId: string };

interface Common {
    // the screen that the step acts on
    on: string;
    // a second person working at the same time. The journey names their role
    window?: 'second';
}
interface InRow { list: string; row: Record<string, string> }
// a "Sort by" button is in the column heading, so it has no row
interface Heading { list: string; row?: undefined }
type MaybeRow = InRow | { list?: undefined; row?: undefined };
type Field = Common & { field: string; clause?: number };

export type Step =
    | { do: 'open'; on: string; window?: 'second'; project?: Ref; issue?: Ref; user?: Ref; milestone?: Ref; query?: Ref }
    | Field & { do: 'fill'; with: Text }
    | Field & { do: 'choose'; option: string | string[] }
    | Field & { do: 'tick'; to: boolean }
    | Common & { do: 'tick row'; to: boolean } & InRow
    | Field & { do: 'attach'; file: string }
    | Common & { do: 'press'; button: string; answer?: 'accept' | 'decline'; value?: string } & (MaybeRow | Heading)
    | Common & { do: 'download'; button: string } & MaybeRow
    | Common & { do: 'read'; value: string }
    | Common & { do: 'read'; list: string }
    | Field & { do: 'read' }
    | Field & { do: 'read options' }
    | Common & { do: 'read button'; button: string } & MaybeRow
    | { do: 'read mail'; to: string }
    | { do: 'open mail link'; to: string; window?: 'second' }
    | { do: 'fetch feed'; feed: string; project?: Ref; query?: Ref; format: 'RSS' | 'Atom'; window?: 'second' }
    | { do: 'call service'; operation: string; with: Record<string, Text | Ref>; window?: 'second' };

export interface Journey {
    // area/short-name, unique
    id: string;
    task: string;
    role: Role;
    secondRole?: Role;
    // bad input, refused access, stale record and so on. Used to report the mix, not to run
    kind: 'normal' | 'bad input' | 'refused' | 'stale';
    steps: Step[];
}
