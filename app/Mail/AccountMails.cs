using System.Globalization;

namespace WebFormsUpgrade.Mail;

// the words are the same as in the old app, except for the reset link's end time and the message about a changed address
public static class AccountMails
{
    public static MailText Registered(string to, string displayName, string userName, DateTime at) => new(to, "New User Registration", $"""
        The following user has just registered:

        Date: {at.ToString("yyyy-MM-dd hh:mm tt", CultureInfo.InvariantCulture)}
        Name: {displayName}
        Username: {userName}
        Email: {to}
        """);

    public static MailText Confirm(string to, string title, string displayName, string link) => new(to, "Steps to activate your new account...", $"""
        Welcome to {title}!

        Hello, {displayName}..  You are receiving this email because you recently created a new account at {title}. Before you can login, however, you need to first visit the following link to confirm your account:

        {link}

        After visiting the above link you can log into the site!

        If you have any problems verifying your account, please reply to this email to get assistance.

        Thanks!
        """);

    public static MailText Reset(string to, string title, string link) => new(to, "Forgot Password", $"""
        Someone has requested a password reset for your {title} account. To reset your password, simply click on the following link:
        {link}
        The link works once, for 1 hour.
        If you did not request this password reset, then no action is required and you can ignore this email.

        Thank you,
        {title}
        """);

    public static MailText EmailChanged(string to, string title) => new(to, "Your email address was changed", $"""
        The email address of your {title} account was changed. New messages go to the new address.
        If you did not change it, please contact the owner of the site.

        Thank you,
        {title}
        """);
}
