namespace WebFormsUpgrade.Domain;

public static class SettingDefaults
{
    // what a new install uses. A migrated install keeps its own rows
    public static readonly IReadOnlyDictionary<string, string> Values = new Dictionary<string, string>
    {
        ["ApplicationTitle"] = "Issue Tracker",
        ["MinimumPasswordLength"] = "12",
        ["SecurityLogDays"] = "180",
        ["SMTPPort"] = "25",
        ["AllowedFileExtensions"] = "*.txt;*.log;*.csv;*.pdf;*.png;*.jpg;*.jpeg;*.gif;*.docx;*.xlsx;*.pptx;*.zip",
        ["EnableGravatar"] = "False",
    };

    public static readonly IReadOnlySet<string> Secret = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "SMTPPassword", "ADPassword" };
}
