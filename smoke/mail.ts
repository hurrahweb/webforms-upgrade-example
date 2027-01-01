// a small mail server for tests: it accepts every message and keeps it in memory
import { createServer, type Server } from 'node:net';

export interface Mail { to: string; subject: string; text: string }

export async function startMailServer(port: number): Promise<{ take(to: string): Promise<Mail>; server: Server }> {
    const mails: Mail[] = [];
    const server = createServer(socket => {
        let buffer = '', to = '', data: string[] | undefined;
        const say = (line: string): void => { socket.write(`${line}\r\n`); };
        say('220 test');
        socket.on('error', () => {});
        socket.on('data', chunk => {
            buffer += chunk;
            for (let end = buffer.indexOf('\r\n'); end >= 0; end = buffer.indexOf('\r\n')) {
                const line = buffer.slice(0, end);
                buffer = buffer.slice(end + 2);
                if (data) {
                    if (line !== '.') { data.push(line.replace(/^\.\./, '.')); continue; }
                    mails.push(read(to, data.join('\n')));
                    data = undefined;
                    say('250 ok');
                } else if (/^DATA/i.test(line)) { data = []; say('354 go'); }
                else if (/^QUIT/i.test(line)) { say('221 bye'); socket.end(); }
                else { to = /^RCPT TO:<([^>]*)>/i.exec(line)?.[1] ?? to; say('250 ok'); }
            }
        });
    });
    await new Promise<void>(resolve => { server.listen(port, '127.0.0.1', resolve); });
    return {
        server,
        async take(to) {
            for (let i = 0; i < 100; i++) {
                const at = mails.findIndex(mail => mail.to === to);
                if (at >= 0) return mails.splice(at, 1)[0]!;
                await new Promise(resolve => { setTimeout(resolve, 100); });
            }
            throw new Error(`No email for ${to}`);
        },
    };
}

function read(to: string, source: string): Mail {
    const split = source.indexOf('\n\n');
    const head = source.slice(0, split).replace(/\n\s+/g, ' ');
    let text = source.slice(split + 2);
    if (/^content-transfer-encoding: quoted-printable/im.test(head))
        text = text.replace(/=\n/g, '').replace(/=([0-9A-F]{2})/g, (_, hex: string) => String.fromCharCode(parseInt(hex, 16)));
    if (/^content-transfer-encoding: base64/im.test(head)) text = Buffer.from(text, 'base64').toString();
    return { to, subject: /^subject: (.*)$/im.exec(head)?.[1] ?? '', text };
}
