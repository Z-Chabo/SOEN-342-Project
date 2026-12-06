// Exactly one selection criterion is supplied for each export.
public abstract record AppointmentExportFilter
{
    public sealed record Professional(int Id) : AppointmentExportFilter;
    public sealed record Patient(int Id) : AppointmentExportFilter;
    public sealed record Referral(string Type) : AppointmentExportFilter;
}
