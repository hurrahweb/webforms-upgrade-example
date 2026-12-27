import type { Value } from '../seed/seed.ts';

const months = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];
const dayLength = 86_400_000;

export interface Names {
    today: Date;
    // project code and issue number, for example "STORE-12", to the issue's title
    issues: Map<string, string>;
}

const written = (days: number): string => `<today${days < 0 ? days : `+${days}`}>`;

// what differs between two runs or two apps although the user sees the same: issue numbers, dates and times, addresses, one-time tokens
export function normalizeText(text: string, { today, issues }: Names): string {
    const day = (year: string, month: string, date: string, whole: string): string => {
        const at = Date.UTC(+year, +month - 1, +date);
        const days = Math.round((at - today.getTime()) / dayLength);
        // a date far away is typed text or "no date", not a date that counts from today
        return new Date(at).getUTCDate() !== +date || Math.abs(days) > 1500 ? whole : written(days);
    };
    return text
        .replace(/\r\n?/g, '\n')
        .replace(/https?:\/\/[^\s"'<>)]+/gi, address => /[?&](?:token|id)=|\/verify/i.test(address) && !/issue/i.test(address) ? '<link>' : address.replace(/^https?:\/\/(?:localhost|127\.0\.0\.1)(?::\d+)?/i, '<site>'))
        .replace(/(IssueDetail\S*?[?&]id=|\/issues?\/)(\d+)/gi, (whole, before, id) => {
            const title = [...issues].find(([key]) => key.endsWith(`-${id}`))?.[1];
            return title === undefined ? whole : `${before}<${title}>`;
        })
        .replace(/\b([A-Za-z][A-Za-z0-9]*)-(\d+)\b/g, (whole, code: string, id) => {
            const title = issues.get(`${code.toUpperCase()}-${id}`);
            return title === undefined ? whole : `${code.toUpperCase()}-<${title}>`;
        })
        .replace(/\b(\d{1,2})\/(\d{1,2})\/(\d{4})\b/g, (whole, month, date, year) => day(year, month, date, whole))
        .replace(/\b(\d{4})-(\d\d)-(\d\d)(?=\b|T)/g, (whole, year, month, date) => day(year, month, date, whole))
        .replace(new RegExp(`\\b(?:(?:Sun|Mon|Tues|Wednes|Thurs|Fri|Satur)day, )?(${months.join('|')}) (\\d{1,2}), (\\d{4})\\b`, 'g'),
            (whole, month, date, year) => day(year, String(months.indexOf(month) + 1), date, whole))
        .replace(/(<today[+-]\d+>)[T ]+\d{1,2}:\d\d(?::\d\d(?:\.\d+)?)?(?: ?[AP]M)?(?: ?(?:Z|UTC|[+-]\d\d:?\d\d))?/gi, '$1 <time>');
}

export function normalize(value: Value, names: Names): Value {
    if (typeof value === 'string') return normalizeText(value, names);
    if (Array.isArray(value)) return value.map(item => normalize(item, names));
    if (value && typeof value === 'object') return Object.fromEntries(Object.entries(value).map(([key, item]) => [key, normalize(item as Value, names)]));
    return value;
}
