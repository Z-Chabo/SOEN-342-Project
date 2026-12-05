public enum ResourceType { ExaminationRoom, Equipment, HumanResource }

public sealed record Resource(int ResourceId, string Name, ResourceType Type, int ClinicLocationId);
