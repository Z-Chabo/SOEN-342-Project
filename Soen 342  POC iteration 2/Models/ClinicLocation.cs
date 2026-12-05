public sealed class ClinicLocation
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
}

public sealed record ProfessionalClinicLocation(int ProfessionalId, int ClinicLocationId);
