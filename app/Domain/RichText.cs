using Ganss.Xss;

namespace WebFormsUpgrade.Domain;

// rich text may hold only these tags, attributes and styles. It is cleaned when it is saved and when it is shown
public static class RichText
{
    private static readonly string[] Tags =
    [
        "a", "b", "blockquote", "br", "caption", "code", "div", "em", "h1", "h2", "h3", "h4", "h5", "h6", "hr", "i", "img", "li", "ol",
        "p", "pre", "s", "span", "strike", "strong", "sub", "sup", "table", "tbody", "td", "tfoot", "th", "thead", "tr", "u", "ul",
    ];

    private static readonly string[] Attributes = ["align", "alt", "colspan", "height", "href", "rowspan", "src", "style", "title", "width"];

    private static readonly string[] Styles =
    [
        "background-color", "border", "color", "font-family", "font-size", "font-style", "font-weight", "height", "margin-left", "text-align",
        "text-decoration", "width",
    ];

    public static string Clean(string html) => Create().Sanitize(html);

    // true when cleaning takes something away, not when it only writes the same HTML in another way
    public static bool HasUnsafeParts(string html)
    {
        if (!html.Contains('<')) return false;
        bool removed = false;
        HtmlSanitizer sanitizer = Create();
        sanitizer.RemovingTag += (_, _) => removed = true;
        sanitizer.RemovingAttribute += (_, _) => removed = true;
        sanitizer.RemovingStyle += (_, _) => removed = true;
        sanitizer.RemovingComment += (_, _) => removed = true;
        sanitizer.Sanitize(html);
        return removed;
    }

    private static HtmlSanitizer Create()
    {
        HtmlSanitizer sanitizer = new();
        Replace(sanitizer.AllowedTags, Tags);
        Replace(sanitizer.AllowedAttributes, Attributes);
        Replace(sanitizer.AllowedCssProperties, Styles);
        Replace(sanitizer.AllowedSchemes, ["http", "https", "mailto"]);
        return sanitizer;
    }

    private static void Replace(ISet<string> set, IEnumerable<string> values)
    {
        set.Clear();
        set.UnionWith(values);
    }
}
