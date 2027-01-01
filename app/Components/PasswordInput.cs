using Microsoft.AspNetCore.Components.Forms;

namespace WebFormsUpgrade.Components;

// a page that comes back after a mistake never repeats the typed password
public class PasswordInput : InputText
{
    protected override string? FormatValueAsString(string? value) => null;
}
