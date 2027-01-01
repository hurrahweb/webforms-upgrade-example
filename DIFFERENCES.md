# Intended differences

Here the new app does something else than the old one on purpose. [MATCH.md](MATCH.md) says how these rules count in the result.
The list grows while the app is built. Each rule is committed before the hidden journeys are opened.

## Everywhere

| | The old app | The new app | Why |
|---|---|---|---|
| D1 | Shows its error page after bad input, such as HTML in a name or a text that is too long. | Stays on the page and shows a message, when the person leaves the field or presses the button. Or it accepts the text and shows it as plain text. | A person can correct a mistake. |
| D2 | Sometimes refuses or saves without a message. | Shows a message. | The person knows what happened. |

## Accounts

| | The old app | The new app | Why |
|---|---|---|---|
| D3 | Changes the password to a random one before it checks the new one. After a refusal, nobody knows the password. | Checks first. A refused password changes nothing. | A mistake cannot lock a person out. |
| D4 | Shows the signed-in name as the person typed it. | Shows the name as it is stored. | One person has one name. |
| D5 | The email with a reset link does not say when the link ends, because it never does. | The link works once, for 1 hour, and the email says so. | An old email cannot open an account. |
| D6 | The recorded message after "Forgot password" ends with the page's footer, "Powered by BugNET 1.0.0.0". | The message is the same, without the footer. | The footer is not part of the message. |

## Not visible in a journey

- A lock after 5 wrong passwords ends after 15 minutes. In the old app, a super user had to remove it. A lock that comes from the old database stays.
- After 30 failed tries in 10 minutes, an address must wait.
- A password change, or an account that is turned off, ends every other open session of that person.
- A new site asks for 12 characters and refuses common passwords. A migrated site keeps its minimum of 7 until a super user raises it.
- Links in confirmation emails hold a secret code and work once, for 24 hours. Links from the old app stop working.
- There is no default account. The command `set-up` makes the first super user.
- When an email address changes, the old address gets a message.
- A log keeps security events, such as logins and password changes, for 180 days.
