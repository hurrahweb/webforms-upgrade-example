namespace WebFormsUpgrade.Migration;

// the old app stores the local time of its server
public class OldClock(TimeZoneInfo zone)
{
    public TimeZoneInfo Zone => zone;

    // an hour that happens twice in autumn counts as the second one (standard time). The report counts these rows
    public DateTime ToUtc(DateTime local)
    {
        DateTime time = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        return DateTime.SpecifyKind(time - zone.GetUtcOffset(time), DateTimeKind.Unspecified);
    }

    public bool IsAmbiguous(DateTime local) => zone.IsAmbiguousTime(DateTime.SpecifyKind(local, DateTimeKind.Unspecified));
}
